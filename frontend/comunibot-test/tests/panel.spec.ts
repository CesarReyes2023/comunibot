import { test, expect, type Page } from '@playwright/test';

const conversationId = '11111111-1111-4111-8111-111111111111';
const outboxId = '22222222-2222-4222-8222-222222222222';
// Synthetic display-only JWT. API is explicitly mocked in these UI tests.
function token(role = 'Administrator', expires = Math.floor(Date.now() / 1000) + 1800) {
  return `${Buffer.from('{}').toString('base64url')}.${Buffer.from(JSON.stringify({ sub: 'ui-test', role, exp: expires })).toString('base64url')}.synthetic`;
}
async function setup(page: Page) {
  await page.route('**/api/health/ready', route => route.fulfill({json: {status: 'ready'}}));
  await page.route('**/swagger/v1/swagger.json', route => route.fulfill({json: {paths: {}}}));
  await page.route('**/api/knowledge/questions', route => route.fulfill({json: []}));
  await page.goto('/');
}
async function login(page: Page, role = 'Administrator') {
  await page.getByLabel('Token de acceso').fill(token(role));
  await page.getByRole('button', {name: 'Entrar al panel'}).click();
  await expect(page.getByRole('heading', {name: 'Resumen', exact: true})).toBeVisible();
}
async function navigate(page: Page, name: string) {
  await page.getByRole('navigation').getByRole('button', {name, exact: true}).click();
}

test('source approval requires human confirmation and sends the reviewed version', async ({page}) => {
  await setup(page); await login(page);
  const entry = {id: outboxId, state: 'draft', version: 1, document: {material: 'basura', title: 'Fuente de prueba', guidance: 'Orientación sintética', sourceUrl: 'https://example.org/source', contactUrl: 'https://example.org/contact', recipient: 'Destino sintético', reviewBy: '2026-12-31'}};
  await page.route('**/api/knowledge**', async route => {
    if (route.request().method() === 'PATCH') {
      expect(route.request().postDataJSON()).toEqual({state: 'approved', version: 1, confirmedReview: true});
      entry.state = 'approved'; entry.version = 2;
    }
    await route.fulfill({json: route.request().url().includes(outboxId) ? entry : [entry]});
  });
  await navigate(page, 'Fuentes');
  await page.getByRole('button', {name: 'Cargar fuentes', exact: true}).click();
  await page.getByRole('button', {name: 'Fuente de prueba · draft', exact: true}).click();
  await expect(page.getByRole('button', {name: 'Aprobar fuente', exact: true})).toBeDisabled();
  await page.getByLabel('He revisado la fuente, su vigencia, orientación y destinatario.').check();
  await page.getByRole('button', {name: 'Aprobar fuente', exact: true}).click();
  await expect(page.getByText('Fuente aprobada. Las respuestas nuevas pueden utilizarla mientras esté vigente.')).toBeVisible();
});

test('draft review binds exact content and clears approval when conversation changes', async ({page}) => {
  await setup(page); await login(page);
  const review = {messageSequence: 12, content: 'BORRADOR SINTÉTICO', contentHash: 'A'.repeat(64), state: 'pending', version: 0, isCurrent: true, evidenceAvailable: true, approvalEffective: false, canSend: false, approvalScope: 'local_operator_test'};
  await page.route(`**/api/conversations/${conversationId}/draft-review`, async route => {
    if (route.request().method() === 'POST') {
      expect(route.request().postDataJSON()).toEqual({messageSequence: 12, contentHash: 'A'.repeat(64), version: 0, decision: 'approved', confirmedLocalTest: true});
      review.state = 'approved'; review.version = 1; review.approvalEffective = true;
    }
    await route.fulfill({json: review});
  });
  await navigate(page, 'Revisión de borradores');
  await page.getByLabel('Conversación para revisar', {exact: true}).fill(conversationId);
  await page.getByRole('button', {name: 'Cargar borrador para revisión'}).click();
  await expect(page.getByRole('button', {name: 'Aprobar prueba local'})).toBeDisabled();
  await page.getByLabel('Revisé el texto completo; confirmo que es una prueba local sin envío.').check();
  await page.getByRole('button', {name: 'Aprobar prueba local'}).click();
  await expect(page.getByText('Aprobación local vigente', {exact: false})).toBeVisible();
  await page.getByLabel('Conversación para revisar', {exact: true}).fill(outboxId);
  await expect(page.getByText('BORRADOR SINTÉTICO')).toHaveCount(0);
});

test('case tracking uses version and clears stale details on conflict', async ({page}) => {
  await setup(page); await login(page);
  const entry = {id: outboxId, conversationId, state: 'open', outcome: null, followUpAt: '2030-01-15T10:30:45.123Z', version: 1, snapshot: {material: 'basura', neighborhood: 'Astoria', intersection: 'Calle A y B', scheduledDate: '2026-01-15'}};
  await page.route(`**/api/conversations/${conversationId}/case`, async route => {
    if (route.request().method() === 'PATCH') {
      expect(route.request().postDataJSON()).toEqual({state: 'in_progress', outcome: null, followUpAt: '2030-01-15T10:30:45.123Z', version: 1});
      await route.fulfill({status: 409}); return;
    }
    await route.fulfill({json: entry});
  });
  await navigate(page, 'Casos');
  await page.getByLabel('Conversación del caso', {exact: true}).fill(conversationId);
  await page.getByRole('button', {name: 'Crear caso del reporte confirmado'}).click();
  await page.getByLabel('Estado del caso', {exact: true}).selectOption('in_progress');
  await page.getByRole('button', {name: 'Guardar seguimiento'}).click();
  await expect(page.getByRole('alert')).toContainText('Consulta el recurso');
  await expect(page.getByRole('button', {name: 'Guardar seguimiento'})).toHaveCount(0);
});

test('local account signs in without pasting a token', async ({page}) => {
  await setup(page);
  await page.route('**/api/auth/local/login', async route => {
    expect(route.request().postDataJSON()).toEqual({username: 'tester', password: 'synthetic-password'});
    await route.fulfill({json: {token: token()}});
  });
  await page.getByLabel('Usuario', {exact: true}).fill('tester');
  await page.getByLabel('Contraseña', {exact: true}).fill('synthetic-password');
  await page.getByRole('button', {name: 'Iniciar sesión', exact: true}).click();
  await expect(page.getByRole('heading', {name: 'Resumen', exact: true})).toBeVisible();
  expect(await page.evaluate(() => [localStorage.length, sessionStorage.length])).toEqual([0, 0]);
});

test('login validates against API, keeps no credentials in browser storage, and logout clears workspace', async ({page}) => {
  await setup(page); await login(page);
  expect(await page.evaluate(() => [localStorage.length, sessionStorage.length])).toEqual([0, 0]);
  await page.getByRole('button', {name: 'Cerrar sesión'}).click();
  await expect(page.getByLabel('Token de acceso')).toHaveValue('');
  await expect(page.getByRole('navigation')).toHaveCount(0);
});

test('invalid signature and expired credentials cannot enter', async ({page}) => {
  await setup(page);
  await page.route('**/swagger/v1/swagger.json', route => route.fulfill({status: 401}));
  await page.getByLabel('Token de acceso').fill(token());
  await page.getByRole('button', {name: 'Entrar al panel'}).click();
  await expect(page.getByRole('alert')).toContainText('credencial no es válida');
  await page.getByLabel('Token de acceso').fill(token('Administrator', 1));
  await page.getByRole('button', {name: 'Entrar al panel'}).click();
  await expect(page.getByRole('alert')).toContainText('token vigente');
});

test('operator navigation excludes administrative controls', async ({page}) => {
  await setup(page); await login(page, 'Operator');
  await expect(page.getByRole('navigation').getByRole('button', {name: 'Operadores'})).toHaveCount(0);
  await expect(page.getByRole('navigation').getByRole('button', {name: 'Asignaciones'})).toHaveCount(0);
});

test('chat sends bearer token, persists returned ID and reloads ordered history', async ({page}) => {
  await setup(page); await login(page);
  await page.route('**/chat', async route => {
    expect(route.request().headers().authorization).toContain('Bearer ');
    expect(route.request().postDataJSON()).toEqual({message: 'No recogieron el reciclaje'});
    await route.fulfill({json: {conversationId, response: 'Respuesta de prueba'}});
  });
  await page.route(`**/api/conversations/${conversationId}`, route => route.fulfill({json: {id: conversationId, messages: [{sequence: 1, role: 'citizen', content: 'No recogieron el reciclaje', createdAt: new Date().toISOString()}]}}));
  await navigate(page, 'Conversaciones');
  await page.getByLabel('Mensaje de prueba').fill('No recogieron el reciclaje');
  await page.getByRole('button', {name: 'Enviar mensaje'}).click();
  await expect(page.getByText('Respuesta de prueba')).toBeVisible();
  await expect(page.locator('#history-id')).toHaveValue(conversationId);
  await page.getByRole('button', {name: 'Cargar historial'}).click();
  await expect(page.getByRole('log')).toContainText('No recogieron el reciclaje');
  await expect(page.getByText('Respuesta de prueba')).toHaveCount(0);
});

test('administrator registers an operator and removes an assignment through 204', async ({page}) => {
  await setup(page); await login(page);
  await page.route('**/api/operators/registration', route => route.fulfill({json: route.request().postDataJSON()}));
  await navigate(page, 'Operadores');
  await page.getByLabel('Identificador del operador (subject)').fill('operator-test');
  await page.getByRole('button', {name: 'Registrar / habilitar'}).click();
  await expect(page.getByText('Operador registrado y habilitado.')).toBeVisible();
  await navigate(page, 'Asignaciones');
  await page.route(`**/api/conversations/${conversationId}/assignment`, route => {
    expect(route.request().postDataJSON()).toEqual({subject: null, issuer: null});
    return route.fulfill({status: 204});
  });
  await page.locator('#assign-id').fill(conversationId);
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', {name: 'Retirar asignación'}).click();
  await expect(page.getByText('Asignación retirada.')).toBeVisible();
});

test('outbox approvals remain unsent and cancellation is final', async ({page}) => {
  await setup(page); await login(page);
  const entry = {id: outboxId, inboxId: conversationId, conversationId, body: 'Acuse fijo de prueba', state: 'pending_review'};
  await page.route('**/api/whatsapp/outbox/**', route => {
    if (route.request().url().endsWith('/approve')) entry.state = 'approved';
    if (route.request().url().endsWith('/cancel')) entry.state = 'cancelled';
    return route.fulfill({json: entry});
  });
  await navigate(page, 'Bandeja de salida');
  await page.getByLabel('ID de acuse existente (outbox)').fill(outboxId);
  await page.getByRole('button', {name: 'Consultar acuse'}).click();
  await page.getByRole('button', {name: 'Aprobar acuse'}).click();
  await expect(page.getByText('Aprobado · sin enviar')).toBeVisible();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', {name: 'Cancelar acuse'}).click();
  await expect(page.getByRole('button', {name: 'Aprobar acuse'})).toBeDisabled();
  await expect(page.getByRole('button', {name: 'Cancelar acuse'})).toBeDisabled();
});

test('failed lookup clears old output and presents actionable error', async ({page}) => {
  await setup(page); await login(page); await navigate(page, 'Conversaciones');
  await page.route('**/api/conversations/**', route => route.fulfill({status: 404}));
  await page.locator('#history-id').fill(conversationId);
  await page.getByRole('button', {name: 'Cargar historial'}).click();
  await expect(page.getByRole('alert')).toContainText('Recurso no disponible');
});

test('an accepted dispatch is not shown as delivered and cannot be cancelled', async ({page}) => {
  await setup(page); await login(page);
  await page.route('**/api/whatsapp/outbox/**', route => route.fulfill({json: {
    id: outboxId, inboxId: conversationId, conversationId, body: 'Acuse de prueba', state: 'accepted'
  }}));
  await navigate(page, 'Bandeja de salida');
  await page.getByLabel('ID de acuse existente (outbox)').fill(outboxId);
  await page.getByRole('button', {name: 'Consultar acuse'}).click();
  await expect(page.getByText('Aceptado por Meta · entrega sin confirmar')).toBeVisible();
  await expect(page.getByRole('button', {name: 'Aprobar acuse'})).toBeDisabled();
  await expect(page.getByRole('button', {name: 'Cancelar acuse'})).toBeDisabled();
});

test('mobile layout fits viewport and session expiry removes private content', async ({page}) => {
  await page.setViewportSize({width: 390, height: 844});
  await setup(page); await login(page);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
  await page.clock.install();
  await page.clock.fastForward(1801000);
  await expect(page.getByLabel('Token de acceso')).toBeVisible();
  await expect(page.getByRole('navigation')).toHaveCount(0);
});

for (const [state, allowed] of Object.entries({open: ['open', 'in_progress'], in_progress: ['in_progress', 'resolved'], resolved: ['in_progress', 'resolved', 'closed'], closed: ['in_progress', 'closed']})) {
  test(`case selector only offers valid transitions from ${state}`, async ({page}) => {
    await setup(page); await login(page);
    await page.route(`**/api/conversations/${conversationId}/case`, route => route.fulfill({json: {
      id: outboxId, conversationId, state, outcome: ['resolved','closed'].includes(state) ? 'collection_completed' : null,
      followUpAt: null, version: 1, snapshot: {material: 'basura', neighborhood: 'Astoria', intersection: 'Calle A y B', scheduledDate: '2026-01-15'}
    }}));
    await navigate(page, 'Casos');
    await page.getByLabel('Conversación del caso', {exact: true}).fill(conversationId);
    await page.getByRole('button', {name: 'Consultar caso', exact: true}).click();
    await expect(page.getByLabel('Estado del caso', {exact: true})).toHaveValue(state);
    expect(await page.locator('#case-state option').evaluateAll(options => options.map(option => (option as HTMLOptionElement).value))).toEqual(allowed);
  });
}
test('saved conversations paginate, open history, and remove stale entries after access is lost',async ({page})=>{
  await setup(page);await login(page);
  const ids=Array.from({length:20},(_,i)=>'10000000-0000-4000-8000-'+String(i+1).padStart(12,'0'));
  let denied=false;
  await page.route('**/api/conversations?*',route=>route.fulfill({json:route.request().url().includes('after=') ? [] : ids.map(id=>({id,createdAt:'2026-11-14T10:00:00Z',lastMessageAt:null,messageCount:2}))}));
  await page.route('**/api/conversations/'+ids[0],route=>denied ? route.fulfill({status:404}) : route.fulfill({json:{id:ids[0],messages:[{sequence:1,role:'assistant',content:'Historial sintético recuperado',createdAt:'2026-11-14T10:00:00Z'}]}}));
  await navigate(page,'Conversaciones');
  await page.getByRole('button',{name:'Actualizar conversaciones',exact:true}).click();
  await page.getByRole('button',{name:'Abrir conversación '+ids[0],exact:true}).click();
  await expect(page.getByRole('log')).toContainText('Historial sintético recuperado');
  await page.getByRole('button',{name:'Siguientes conversaciones',exact:true}).click();
  await expect(page.getByText('No hay conversaciones disponibles en esta página.')).toBeVisible();
  await page.getByRole('button',{name:'Actualizar conversaciones',exact:true}).click();
  denied=true;
  await page.getByRole('button',{name:'Abrir conversación '+ids[0],exact:true}).click();
  await expect(page.getByRole('alert')).toContainText('Recurso no disponible');
  await expect(page.getByRole('log')).not.toContainText('Historial sintético recuperado');
  await expect(page.getByRole('button',{name:'Abrir conversación '+ids[0],exact:true})).toHaveCount(0);
});
