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
  await expect(page.locator('html')).toHaveAttribute('lang', 'en');
  await expect(page).toHaveTitle('Comunibot · Operations dashboard');
}
async function login(page: Page, role = 'Administrator') {
  await page.getByLabel('Access token').fill(token(role));
  await page.getByRole('button', {name: 'Open dashboard'}).click();
  await expect(page.getByRole('heading', {name: 'Overview', exact: true})).toBeVisible();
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
  await navigate(page, 'Sources');
  await page.getByRole('button', {name: 'Load sources', exact: true}).click();
  await page.getByRole('button', {name: 'Fuente de prueba · draft', exact: true}).click();
  await expect(page.getByRole('button', {name: 'Approve source', exact: true})).toBeDisabled();
  await page.getByLabel('I have reviewed the source, its validity, guidance and recipient.').check();
  await page.getByRole('button', {name: 'Approve source', exact: true}).click();
  await expect(page.getByText('Source approved. New responses may use it while it remains valid.')).toBeVisible();
});

test('draft review binds exact content and clears approval when conversation changes', async ({page}) => {
  await setup(page); await login(page);
  const review = {messageSequence: 12, content: 'DRAFT SINTÉTICO', contentHash: 'A'.repeat(64), state: 'pending', version: 0, isCurrent: true, evidenceAvailable: true, approvalEffective: false, canSend: false, approvalScope: 'local_operator_test'};
  await page.route(`**/api/conversations/${conversationId}/draft-review`, async route => {
    if (route.request().method() === 'POST') {
      expect(route.request().postDataJSON()).toEqual({messageSequence: 12, contentHash: 'A'.repeat(64), version: 0, decision: 'approved', confirmedLocalTest: true});
      review.state = 'approved'; review.version = 1; review.approvalEffective = true;
    }
    await route.fulfill({json: review});
  });
  await navigate(page, 'Draft reviews');
  await page.getByLabel('Conversation to review', {exact: true}).fill(conversationId);
  await page.getByRole('button', {name: 'Load draft for review'}).click();
  await expect(page.getByRole('button', {name: 'Approve local test'})).toBeDisabled();
  await page.getByLabel('I reviewed the full text and confirm this is a local test without sending.').check();
  await page.getByRole('button', {name: 'Approve local test'}).click();
  await expect(page.getByText('Local approval valid', {exact: false})).toBeVisible();
  await page.getByLabel('Conversation to review', {exact: true}).fill(outboxId);
  await expect(page.getByText('DRAFT SINTÉTICO')).toHaveCount(0);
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
  await navigate(page, 'Cases');
  await page.getByLabel('Case conversation', {exact: true}).fill(conversationId);
  await page.getByRole('button', {name: 'Create case from confirmed report'}).click();
  await page.getByLabel('Case status', {exact: true}).selectOption('in_progress');
  await page.getByRole('button', {name: 'Save follow-up'}).click();
  await expect(page.getByRole('alert')).toContainText('Reload the resource');
  await expect(page.getByRole('button', {name: 'Save follow-up'})).toHaveCount(0);
});

test('local account signs in without pasting a token', async ({page}) => {
  await setup(page);
  await page.route('**/api/auth/local/login', async route => {
    expect(route.request().postDataJSON()).toEqual({username: 'tester', password: 'synthetic-password'});
    await route.fulfill({json: {token: token()}});
  });
  await page.getByLabel('Username', {exact: true}).fill('tester');
  await page.getByLabel('Password', {exact: true}).fill('synthetic-password');
  await page.getByRole('button', {name: 'Sign in', exact: true}).click();
  await expect(page.getByRole('heading', {name: 'Overview', exact: true})).toBeVisible();
  expect(await page.evaluate(() => [localStorage.length, sessionStorage.length])).toEqual([0, 0]);
});

test('login validates against API, keeps no credentials in browser storage, and logout clears workspace', async ({page}) => {
  await setup(page); await login(page);
  expect(await page.evaluate(() => [localStorage.length, sessionStorage.length])).toEqual([0, 0]);
  await page.getByRole('button', {name: 'Sign out'}).click();
  await expect(page.getByLabel('Access token')).toHaveValue('');
  await expect(page.getByRole('navigation')).toHaveCount(0);
});

test('invalid signature and expired credentials cannot enter', async ({page}) => {
  await setup(page);
  await page.route('**/swagger/v1/swagger.json', route => route.fulfill({status: 401}));
  await page.getByLabel('Access token').fill(token());
  await page.getByRole('button', {name: 'Open dashboard'}).click();
  await expect(page.getByRole('alert')).toContainText('credential is invalid');
  await page.getByLabel('Access token').fill(token('Administrator', 1));
  await page.getByRole('button', {name: 'Open dashboard'}).click();
  await expect(page.getByRole('alert')).toContainText('valid token');
});

test('operator navigation excludes administrative controls', async ({page}) => {
  await setup(page); await login(page, 'Operator');
  await expect(page.getByRole('navigation').getByRole('button', {name: 'Operators'})).toHaveCount(0);
  await expect(page.getByRole('navigation').getByRole('button', {name: 'Assignments'})).toHaveCount(0);
});

test('chat sends bearer token, persists returned ID and reloads ordered history', async ({page}) => {
  await setup(page); await login(page);
  await page.route('**/chat', async route => {
    expect(route.request().headers().authorization).toContain('Bearer ');
    expect(route.request().postDataJSON()).toEqual({message: 'No recogieron el reciclaje'});
    await route.fulfill({json: {conversationId, response: 'Respuesta de prueba'}});
  });
  await page.route(`**/api/conversations/${conversationId}`, route => route.fulfill({json: {id: conversationId, messages: [{sequence: 1, role: 'citizen', content: 'No recogieron el reciclaje', createdAt: new Date().toISOString()}]}}));
  await navigate(page, 'Conversations');
  await page.getByLabel('Test message').fill('No recogieron el reciclaje');
  await page.getByRole('button', {name: 'Send message'}).click();
  await expect(page.getByText('Respuesta de prueba')).toBeVisible();
  await expect(page.locator('#history-id')).toHaveValue(conversationId);
  await page.getByRole('button', {name: 'Load history'}).click();
  await expect(page.getByRole('log')).toContainText('No recogieron el reciclaje');
  await expect(page.getByText('Respuesta de prueba')).toHaveCount(0);
});

test('administrator registers an operator and removes an assignment through 204', async ({page}) => {
  await setup(page); await login(page);
  await page.route('**/api/operators/registration', route => route.fulfill({json: route.request().postDataJSON()}));
  await navigate(page, 'Operators');
  await page.getByLabel('Operator identifier (subject)').fill('operator-test');
  await page.getByRole('button', {name: 'Register / enable'}).click();
  await expect(page.getByText('Operator registered and enabled.')).toBeVisible();
  await navigate(page, 'Assignments');
  await page.route(`**/api/conversations/${conversationId}/assignment`, route => {
    expect(route.request().postDataJSON()).toEqual({subject: null, issuer: null});
    return route.fulfill({status: 204});
  });
  await page.locator('#assign-id').fill(conversationId);
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', {name: 'Remove assignment'}).click();
  await expect(page.getByText('Assignment removed.')).toBeVisible();
});

test('outbox approvals remain unsent and cancellation is final', async ({page}) => {
  await setup(page); await login(page);
  const entry = {id: outboxId, inboxId: conversationId, conversationId, body: 'Acknowledgement fijo de prueba', state: 'pending_review'};
  await page.route('**/api/whatsapp/outbox/**', route => {
    if (route.request().url().endsWith('/approve')) entry.state = 'approved';
    if (route.request().url().endsWith('/cancel')) entry.state = 'cancelled';
    return route.fulfill({json: entry});
  });
  await navigate(page, 'Outbox');
  await page.getByLabel('Existing acknowledgement ID (outbox)').fill(outboxId);
  await page.getByRole('button', {name: 'View acknowledgement'}).click();
  await page.getByRole('button', {name: 'Approve acknowledgement'}).click();
  await expect(page.getByText('Approved · not sent')).toBeVisible();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', {name: 'Cancel acknowledgement'}).click();
  await expect(page.getByRole('button', {name: 'Approve acknowledgement'})).toBeDisabled();
  await expect(page.getByRole('button', {name: 'Cancel acknowledgement'})).toBeDisabled();
});

test('failed lookup clears old output and presents actionable error', async ({page}) => {
  await setup(page); await login(page); await navigate(page, 'Conversations');
  await page.route('**/api/conversations/**', route => route.fulfill({status: 404}));
  await page.locator('#history-id').fill(conversationId);
  await page.getByRole('button', {name: 'Load history'}).click();
  await expect(page.getByRole('alert')).toContainText('Resource unavailable');
});

test('an accepted dispatch is not shown as delivered and cannot be cancelled', async ({page}) => {
  await setup(page); await login(page);
  await page.route('**/api/whatsapp/outbox/**', route => route.fulfill({json: {
    id: outboxId, inboxId: conversationId, conversationId, body: 'Acknowledgement de prueba', state: 'accepted'
  }}));
  await navigate(page, 'Outbox');
  await page.getByLabel('Existing acknowledgement ID (outbox)').fill(outboxId);
  await page.getByRole('button', {name: 'View acknowledgement'}).click();
  await expect(page.getByText('Accepted by Meta · delivery unconfirmed')).toBeVisible();
  await expect(page.getByRole('button', {name: 'Approve acknowledgement'})).toBeDisabled();
  await expect(page.getByRole('button', {name: 'Cancel acknowledgement'})).toBeDisabled();
});

test('mobile layout fits viewport and session expiry removes private content', async ({page}) => {
  await page.setViewportSize({width: 390, height: 844});
  await setup(page); await login(page);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
  await page.clock.install();
  await page.clock.fastForward(1801000);
  await expect(page.getByLabel('Access token')).toBeVisible();
  await expect(page.getByRole('navigation')).toHaveCount(0);
});

for (const [state, allowed] of Object.entries({open: ['open', 'in_progress'], in_progress: ['in_progress', 'resolved'], resolved: ['in_progress', 'resolved', 'closed'], closed: ['in_progress', 'closed']})) {
  test(`case selector only offers valid transitions from ${state}`, async ({page}) => {
    await setup(page); await login(page);
    await page.route(`**/api/conversations/${conversationId}/case`, route => route.fulfill({json: {
      id: outboxId, conversationId, state, outcome: ['resolved','closed'].includes(state) ? 'collection_completed' : null,
      followUpAt: null, version: 1, snapshot: {material: 'basura', neighborhood: 'Astoria', intersection: 'Calle A y B', scheduledDate: '2026-01-15'}
    }}));
    await navigate(page, 'Cases');
    await page.getByLabel('Case conversation', {exact: true}).fill(conversationId);
    await page.getByRole('button', {name: 'View case', exact: true}).click();
    await expect(page.getByLabel('Case status', {exact: true})).toHaveValue(state);
    expect(await page.locator('#case-state option').evaluateAll(options => options.map(option => (option as HTMLOptionElement).value))).toEqual(allowed);
  });
}
test('saved conversations paginate, open history, and remove stale entries after access is lost',async ({page})=>{
  await setup(page);await login(page);
  const ids=Array.from({length:20},(_,i)=>'10000000-0000-4000-8000-'+String(i+1).padStart(12,'0'));
  let denied=false;
  await page.route('**/api/conversations?*',route=>route.fulfill({json:route.request().url().includes('after=') ? [] : ids.map(id=>({id,createdAt:'2026-11-14T10:00:00Z',lastMessageAt:null,messageCount:2}))}));
  await page.route('**/api/conversations/'+ids[0],route=>denied ? route.fulfill({status:404}) : route.fulfill({json:{id:ids[0],messages:[{sequence:1,role:'assistant',content:'Historial sintético recuperado',createdAt:'2026-11-14T10:00:00Z'}]}}));
  await navigate(page,'Conversations');
  await page.getByRole('button',{name:'Refresh conversations',exact:true}).click();
  await page.getByRole('button',{name:'Open conversation '+ids[0],exact:true}).click();
  await expect(page.getByRole('log')).toContainText('Historial sintético recuperado');
  await page.getByRole('button',{name:'Next conversations',exact:true}).click();
  await expect(page.getByText('No conversations available on this page.')).toBeVisible();
  await page.getByRole('button',{name:'Refresh conversations',exact:true}).click();
  denied=true;
  await page.getByRole('button',{name:'Open conversation '+ids[0],exact:true}).click();
  await expect(page.getByRole('alert')).toContainText('Resource unavailable');
  await expect(page.getByRole('log')).not.toContainText('Historial sintético recuperado');
  await expect(page.getByRole('button',{name:'Open conversation '+ids[0],exact:true})).toHaveCount(0);
});
