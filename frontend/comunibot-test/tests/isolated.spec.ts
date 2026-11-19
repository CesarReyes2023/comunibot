import {test, expect, type Page} from '@playwright/test';

// Only run against the separate local API and a disposable PostgreSQL schema.
// Never approve synthetic knowledge in the developer's working database.
test('sources, exact draft review and outbox work with real isolated persistence', async ({page}) => {
  test.setTimeout(120000);
  if (process.env.COMUNIBOT_TEST_API_URL !== 'http://127.0.0.1:5106') throw new Error('An isolated local API on port 5106 is required.');
  const username = process.env.COMUNIBOT_LOCAL_USERNAME;
  const password = process.env.COMUNIBOT_LOCAL_PASSWORD;
  const inboxId = process.env.COMUNIBOT_TEST_INBOX_ID;
  if (!username || !password || !inboxId) throw new Error('Isolated credentials and processed inbox fixture are required.');
  await page.goto('/');
  await page.getByLabel('Usuario', {exact: true}).fill(username);
  await page.getByLabel('Contraseña', {exact: true}).fill(password);
  await page.getByRole('button', {name: 'Iniciar sesión', exact: true}).click();
  await expect(page.getByRole('heading', {name: 'Resumen', exact: true})).toBeVisible();
  const navigate = async (name: string) => page.getByRole('navigation').getByRole('button', {name, exact: true}).click();
  await navigate('Fuentes');
  const title = `Fuente sintética aislada ${Date.now()}`;
  await page.getByLabel('Título de la fuente').fill(title);
  await page.getByLabel('Enlace a la fuente').fill('https://example.org/source');
  await page.getByLabel('Destinatario institucional').fill('Destinatario sintético de prueba');
  await page.getByLabel('Canal oficial de contacto').fill('https://example.org/contact');
  await page.getByLabel('Revisar de nuevo antes de').fill(new Date(Date.now() + 86400000 * 7).toISOString().slice(0, 10));
  await page.getByLabel('Orientación que podrá ver el ciudadano').fill('Orientación sintética para probar el panel, no aplicable a ciudadanos.');
  await page.getByRole('button', {name: 'Guardar fuente pendiente', exact: true}).click();
  await expect(page.getByText('Fuente guardada, pendiente de revisión humana.', {exact: true})).toBeVisible();
  await expect(page.getByRole('button', {name: 'Aprobar fuente', exact: true})).toBeDisabled();
  await page.getByLabel('He revisado la fuente, su vigencia, orientación y destinatario.').check();
  await page.getByRole('button', {name: 'Aprobar fuente', exact: true}).click();
  await expect(page.getByText('Fuente aprobada. Las respuestas nuevas pueden utilizarla mientras esté vigente.', {exact: true})).toBeVisible();
  await navigate('Conversaciones');
  let conversationId = '';
  for (const message of ['basura', 'Queens', 'Astoria', '31st Ave y 35th St', '2026-01-15', 'confirmar']) {
    await page.getByLabel('Mensaje de prueba').fill(message);
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/chat') && r.request().method() === 'POST'),
      page.getByRole('button', {name: 'Enviar mensaje'}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    const result = await response.json(); conversationId = result.conversationId;
    await expect(page.getByRole('log')).toContainText(result.response);
  }
  await expect(page.getByRole('log')).toContainText('Destinatario sintético de prueba');
  await navigate('Revisión de borradores');
  await page.getByLabel('Conversación para revisar').fill(conversationId);
  await page.getByRole('button', {name: 'Cargar borrador para revisión'}).click();
  await expect(page.getByRole('button', {name: 'Aprobar prueba local'})).toBeDisabled();
  await page.getByLabel('Revisé el texto completo; confirmo que es una prueba local sin envío.').check();
  await page.getByRole('button', {name: 'Aprobar prueba local'}).click();
  await expect(page.getByText('Estado: approved · Aprobación local vigente', {exact: true})).toBeVisible();
  await navigate('Fuentes');
  await page.getByLabel('He revisado la fuente, su vigencia, orientación y destinatario.').check();
  await page.getByRole('button', {name: 'Retirar fuente', exact: true}).click();
  await expect(page.getByText('Fuente retirada de respuestas nuevas.', {exact: true})).toBeVisible();
  await navigate('Revisión de borradores');
  await page.getByRole('button', {name: 'Cargar borrador para revisión'}).click();
  await expect(page.getByText('Estado: approved · Sin aprobación local vigente', {exact: true})).toBeVisible();
  await page.getByLabel('Revisé el texto completo; confirmo que es una prueba local sin envío.').check();
  await page.getByRole('button', {name: 'Revocar aprobación local'}).click();
  await expect(page.getByText('Estado: revoked · Sin aprobación local vigente', {exact: true})).toBeVisible();
  await navigate('Bandeja de salida');
  await page.getByLabel('ID de entrada procesada (inbox)').fill(inboxId);
  await page.getByRole('button', {name: 'Preparar acuse', exact: true}).click();
  await expect(page.getByText('Pendiente de revisión', {exact: true})).toBeVisible();
  const outboxId = await page.getByLabel('ID de acuse existente (outbox)').inputValue();
  await page.getByRole('button', {name: 'Aprobar acuse', exact: true}).click();
  await expect(page.getByText('Aprobado · sin enviar', {exact: true})).toBeVisible();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', {name: 'Cancelar acuse', exact: true}).click();
  await expect(page.getByText('Cancelado', {exact: true})).toBeVisible();
  await page.getByLabel('ID de acuse existente (outbox)').fill(outboxId);
  await page.getByRole('button', {name: 'Consultar acuse', exact: true}).click();
  await expect(page.getByRole('button', {name: 'Aprobar acuse', exact: true})).toBeDisabled();
  await expect(page.getByRole('button', {name: 'Cancelar acuse', exact: true})).toBeDisabled();
});
