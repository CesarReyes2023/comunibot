import { test, expect, type Page } from '@playwright/test';

async function signIn(page: Page) {
  await page.goto('/');
  const username = process.env.COMUNIBOT_LOCAL_USERNAME;
  const password = process.env.COMUNIBOT_LOCAL_PASSWORD;
  if (username && password) {
    await page.getByLabel('Usuario', {exact: true}).fill(username);
    await page.getByLabel('Contraseña', {exact: true}).fill(password);
    await page.getByRole('button', {name: 'Iniciar sesión', exact: true}).click();
  } else {
    const token = process.env.COMUNIBOT_OPERATOR_TOKEN;
    if (!token) throw new Error('Define local login environment variables or COMUNIBOT_OPERATOR_TOKEN.');
    await page.getByLabel('Token de acceso').fill(token);
    await page.getByRole('button', {name: 'Entrar al panel'}).click();
  }
  await expect(page.getByRole('heading', {name: 'Resumen', exact: true})).toBeVisible();
}

async function navigate(page: Page, name: string) {
  await page.getByRole('navigation').getByRole('button', {name, exact: true}).click();
}

// Opt-in integration: no interception of HTTP or replacement of persistence.
test('administrator operates the real API through the panel', async ({ page }) => {
  test.setTimeout(90000);
  const subject = `frontend-test-${Date.now()}`;
  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Resumen', exact: true })).toBeVisible();
  await expect(page.getByRole('status')).toContainText('Sistema disponible');
  await page.getByRole('navigation').getByRole('button', { name: 'Operadores', exact: true }).click();
  await page.getByLabel('Identificador del operador (subject)').fill(subject);
  await page.getByRole('button', { name: 'Registrar / habilitar' }).click();
  await expect(page.getByText('Operador registrado y habilitado.')).toBeVisible();
  await page.getByRole('button', { name: 'Consultar operador' }).click();
  await expect(page.locator('.result')).toContainText(subject);
  await page.getByRole('navigation').getByRole('button', { name: 'Conversaciones', exact: true }).click();
  await page.getByLabel('Mensaje de prueba').fill('Prueba ficticia del panel: no recogieron el reciclaje en Queens.');
  await page.getByRole('button', { name: 'Enviar mensaje' }).click();
  await expect(page.getByText('Mensaje guardado. Puedes volver a cargar su historial.')).toBeVisible();
  const id = await page.locator('#history-id').inputValue();
  expect(id).toMatch(/^[a-f0-9-]{36}$/i);
  await page.getByRole('button', { name: 'Cargar historial' }).click();
  await expect(page.getByRole('log')).toContainText('confirma el distrito escribiendo Queens');
  await expect(page.getByRole('log').locator('article')).toHaveCount(2);
  await page.getByRole('navigation').getByRole('button', { name: 'Asignaciones', exact: true }).click();
  await page.locator('#assign-id').fill(id);
  await page.locator('#assign-subject').fill(subject);
  await page.getByRole('button', { name: 'Guardar asignación' }).click();
  await expect(page.getByText('Conversación asignada al operador.')).toBeVisible();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Retirar asignación' }).click();
  await expect(page.getByText('Asignación retirada.')).toBeVisible();
  await page.getByRole('navigation').getByRole('button', { name: 'Operadores', exact: true }).click();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Deshabilitar', exact: true }).click();
  await expect(page.getByText('Operador deshabilitado.')).toBeVisible();
  await page.getByRole('navigation').getByRole('button', { name: 'Resumen', exact: true }).click();
  await page.screenshot({ path: '../../entregables/Comunibot-panel-desktop.png', fullPage: true });
  await page.setViewportSize({width: 390, height: 844});
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
  await page.screenshot({ path: '../../entregables/Comunibot-panel-movil.png', fullPage: true });
  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await expect(page.getByLabel('Token de acceso')).toHaveValue('');
});

test('confirmed report keeps human attention and case history across reload', async ({page}) => {
  test.setTimeout(120000);
  await signIn(page);
  await navigate(page, 'Conversaciones');
  let id = '';
  for (const message of ['basura', 'Queens', 'persona', 'Astoria', '31st Ave y 35th St', '2026-01-15', 'confirmar']) {
    await page.getByLabel('Mensaje de prueba').fill(message);
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/chat') && r.request().method() === 'POST'),
      page.getByRole('button', {name: 'Enviar mensaje'}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    const result = await response.json(); id = result.conversationId;
    await expect(page.getByRole('log')).toContainText(result.response);
  }
  await expect(page.getByRole('log')).toContainText('BORRADOR PARA REVISIÓN');
  await navigate(page, 'Atención humana');
  await page.getByLabel('Conversación para atención humana', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'Consultar atención', exact: true}).click();
  await expect(page.getByText('Estado: pending · Motivo: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Iniciar atención', exact: true}).click();
  await expect(page.getByText('Estado: in_progress · Motivo: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Cerrar atención', exact: true}).click();
  await expect(page.getByText('Estado: closed · Motivo: citizen_request', {exact: true})).toBeVisible();
  await navigate(page, 'Casos');
  await page.getByLabel('Conversación del caso', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'Crear caso del reporte confirmado', exact: true}).click();
  await expect(page.getByLabel('Estado del caso', {exact: true})).toHaveValue('open');
  for (const state of ['in_progress', 'resolved', 'closed']) {
    await page.getByLabel('Estado del caso', {exact: true}).selectOption(state);
    if (state !== 'in_progress') await page.getByLabel('Resultado registrado por el operador').selectOption('collection_completed');
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/case') && r.request().method() === 'PATCH'),
      page.getByRole('button', {name: 'Guardar seguimiento', exact: true}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    await expect(page.getByLabel('Estado del caso', {exact: true})).toHaveValue(state);
  }
  await page.reload();
  await signIn(page);
  await navigate(page, 'Casos');
  await page.getByLabel('Conversación del caso', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'Consultar caso', exact: true}).click();
  await expect(page.getByLabel('Estado del caso', {exact: true})).toHaveValue('closed');
  await page.getByRole('button', {name: 'Ver historial del caso', exact: true}).click();
  await expect(page.getByText(/closed · collection_completed · revisión 4$/)).toBeVisible();
  await navigate(page, 'Conversaciones');
  await page.locator('#history-id').fill(id);
  await page.getByRole('button', {name: 'Cargar historial', exact: true}).click();
  await expect(page.getByRole('log').locator('article')).toHaveCount(14);
  await expect(page.getByRole('log')).toContainText('Astoria');
  await page.getByLabel('Mensaje de prueba').fill('persona');
  await page.getByRole('button', {name: 'Enviar mensaje'}).click();
  await expect(page.getByRole('log').locator('article')).toHaveCount(16);
  await navigate(page, 'Atención humana');
  await page.getByLabel('Conversación para atención humana', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'Consultar atención', exact: true}).click();
  await expect(page.getByText('Estado: pending · Motivo: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Iniciar atención', exact: true}).click();
  await expect(page.getByRole('button', {name: 'Cerrar atención', exact: true})).toBeEnabled();
  await page.getByRole('button', {name: 'Cerrar atención', exact: true}).click();
  await expect(page.getByText('Estado: closed · Motivo: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Cerrar sesión', exact: true}).click();
  await expect(page.getByLabel('Contraseña', {exact: true})).toHaveValue('');
});
// Requires the reviewed community catalog imported into the local API.
test('community catalog answers with official sources and preserves history', async ({page}) => {
  test.setTimeout(120000);
  await signIn(page);
  await navigate(page, 'Conversaciones');
  let conversationId = '';
  for (const message of ['temas', '1', '1.1', 'busco trabajo']) {
    await page.getByLabel('Mensaje de prueba').fill(message);
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/chat') && r.request().method() === 'POST'),
      page.getByRole('button', {name:/^Enviar mensaje/}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    const result = await response.json(); conversationId = result.conversationId;
    await expect(page.getByRole('log')).toContainText(result.response);
    if (message === 'temas') expect(result.response).toContain('10. Parques');
    if (message === '1') expect(result.response).toContain('1.5');
    if (message === '1.1') {expect(result.response).toContain('Homebase');expect(result.response).toContain('https://home4.nyc.gov/');}
    if (message === 'busco trabajo') {expect(result.response).toContain('Workforce1');expect(result.response).toContain('https://access.nyc.gov/');}
  }
  await page.getByRole('button', {name:'Cargar historial',exact:true}).click();
  await expect(page.getByRole('log')).toContainText('Workforce1');
  await expect(page.getByRole('log')).toContainText('Homebase');
  await navigate(page,'Fuentes');
  await expect(page.locator('#knowledge-material option')).toHaveCount(52);
  await page.locator('#knowledge-material').selectOption('faq-08-01');
  await expect(page.locator('#knowledge-material')).toHaveValue('faq-08-01');
  console.log('Community FAQ conversation verified: '+conversationId);
});

test('saved conversation opens from the real paginated list after reload',async ({page})=>{
  test.setTimeout(180000);
  await signIn(page);await navigate(page,'Conversaciones');
  await page.getByLabel('Mensaje de prueba').fill('temas');
  const [response]=await Promise.all([page.waitForResponse(r=>r.url().endsWith('/chat')&&r.request().method()==='POST'),page.getByRole('button',{name:/^Enviar mensaje/}).click()]);
  expect(response.ok()).toBeTruthy(); const result=await response.json();
  await expect(page.getByRole('log')).toContainText(result.response);
  await page.reload();await signIn(page);await navigate(page,'Conversaciones');
  await Promise.all([page.waitForResponse(r=>r.url().includes('/api/conversations?')&&r.request().method()==='GET'),page.getByRole('button',{name:'Actualizar conversaciones',exact:true}).click()]);
  await expect(page.getByText('Procesando…',{exact:true})).toHaveCount(0);
  const target=page.getByRole('button',{name:'Abrir conversación '+result.conversationId,exact:true});
  for(let i=0;i<50 && await target.count()===0;i++) {
    const next=page.getByRole('button',{name:'Siguientes conversaciones',exact:true});
    await expect(next).toBeVisible();
    await Promise.all([page.waitForResponse(r=>r.url().includes('/api/conversations?')&&r.request().method()==='GET'),next.click()]);
    await expect(page.getByText('Procesando…',{exact:true})).toHaveCount(0);
  }
  await target.click();await expect(page.getByRole('log')).toContainText('10. Parques');
  await expect(page.locator('#history-id')).toHaveValue(result.conversationId);
});
