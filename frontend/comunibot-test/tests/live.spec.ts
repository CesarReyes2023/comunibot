import { test, expect, type Page } from '@playwright/test';

async function signIn(page: Page) {
  await page.goto('/');
  const username = process.env.COMUNIBOT_LOCAL_USERNAME;
  const password = process.env.COMUNIBOT_LOCAL_PASSWORD;
  if (username && password) {
    await page.getByLabel('Username', {exact: true}).fill(username);
    await page.getByLabel('Password', {exact: true}).fill(password);
    await page.getByRole('button', {name: 'Sign in', exact: true}).click();
  } else {
    const token = process.env.COMUNIBOT_OPERATOR_TOKEN;
    if (!token) throw new Error('Define local login environment variables or COMUNIBOT_OPERATOR_TOKEN.');
    await page.getByLabel('Access token').fill(token);
    await page.getByRole('button', {name: 'Open dashboard'}).click();
  }
  await expect(page.getByRole('heading', {name: 'Overview', exact: true})).toBeVisible();
}

async function navigate(page: Page, name: string) {
  await page.getByRole('navigation').getByRole('button', {name, exact: true}).click();
}

// Opt-in integration: no interception of HTTP or replacement of persistence.
test('administrator operates the real API through the panel', async ({ page }) => {
  test.setTimeout(90000);
  const subject = `frontend-test-${Date.now()}`;
  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Overview', exact: true })).toBeVisible();
  await expect(page.getByRole('status')).toContainText('System available');
  await page.getByRole('navigation').getByRole('button', { name: 'Operators', exact: true }).click();
  await page.getByLabel('Operator identifier (subject)').fill(subject);
  await page.getByRole('button', { name: 'Register / enable' }).click();
  await expect(page.getByText('Operator registered and enabled.')).toBeVisible();
  await page.getByRole('button', { name: 'Look up operator' }).click();
  await expect(page.locator('.result')).toContainText(subject);
  await page.getByRole('navigation').getByRole('button', { name: 'Conversations', exact: true }).click();
  await page.getByLabel('Test message').fill('Test report: my recycling was not collected in Queens.');
  await page.getByRole('button', { name: 'Send message' }).click();
  await expect(page.getByText('Message saved. You can reload its history.')).toBeVisible();
  const id = await page.locator('#history-id').inputValue();
  expect(id).toMatch(/^[a-f0-9-]{36}$/i);
  await page.getByRole('button', { name: 'Load history' }).click();
  await expect(page.getByRole('log')).toContainText('confirm the borough by entering Queens');
  await expect(page.getByRole('log').locator('article')).toHaveCount(2);
  await page.getByRole('navigation').getByRole('button', { name: 'Assignments', exact: true }).click();
  await page.locator('#assign-id').fill(id);
  await page.locator('#assign-subject').fill(subject);
  await page.getByRole('button', { name: 'Save assignment' }).click();
  await expect(page.getByText('Conversation assigned to the operator.')).toBeVisible();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Remove assignment' }).click();
  await expect(page.getByText('Assignment removed.')).toBeVisible();
  await page.getByRole('navigation').getByRole('button', { name: 'Operators', exact: true }).click();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Disable', exact: true }).click();
  await expect(page.getByText('Operator disabled.')).toBeVisible();
  await page.getByRole('navigation').getByRole('button', { name: 'Overview', exact: true }).click();
  await page.screenshot({ path: '../../entregables/Comunibot-panel-desktop.png', fullPage: true });
  await page.setViewportSize({width: 390, height: 844});
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
  await page.screenshot({ path: '../../entregables/Comunibot-panel-movil.png', fullPage: true });
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByLabel('Access token')).toHaveValue('');
});

test('confirmed report keeps human attention and case history across reload', async ({page}) => {
  test.setTimeout(120000);
  await signIn(page);
  await navigate(page, 'Conversations');
  let id = '';
  for (const message of ['garbage', 'Queens', 'human', 'Astoria', '31st Ave y 35th St', '2026-01-15', 'confirm']) {
    await page.getByLabel('Test message').fill(message);
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/chat') && r.request().method() === 'POST'),
      page.getByRole('button', {name: 'Send message'}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    const result = await response.json(); id = result.conversationId;
    await expect(page.getByRole('log')).toContainText(result.response);
  }
  await expect(page.getByRole('log')).toContainText('DRAFT FOR REVIEW');
  await navigate(page, 'Human support');
  await page.getByLabel('Conversation for human support', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'View support request', exact: true}).click();
  await expect(page.getByText('Status: pending · Reason: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Start support', exact: true}).click();
  await expect(page.getByText('Status: in_progress · Reason: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Close support', exact: true}).click();
  await expect(page.getByText('Status: closed · Reason: citizen_request', {exact: true})).toBeVisible();
  await navigate(page, 'Cases');
  await page.getByLabel('Case conversation', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'Create case from confirmed report', exact: true}).click();
  await expect(page.getByLabel('Case status', {exact: true})).toHaveValue('open');
  for (const state of ['in_progress', 'resolved', 'closed']) {
    await page.getByLabel('Case status', {exact: true}).selectOption(state);
    if (state !== 'in_progress') await page.getByLabel('Outcome recorded by the operator').selectOption('collection_completed');
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/case') && r.request().method() === 'PATCH'),
      page.getByRole('button', {name: 'Save follow-up', exact: true}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    await expect(page.getByLabel('Case status', {exact: true})).toHaveValue(state);
  }
  await page.reload();
  await signIn(page);
  await navigate(page, 'Cases');
  await page.getByLabel('Case conversation', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'View case', exact: true}).click();
  await expect(page.getByLabel('Case status', {exact: true})).toHaveValue('closed');
  await page.getByRole('button', {name: 'View case history', exact: true}).click();
  await expect(page.getByText(/closed · collection_completed · revision 4$/)).toBeVisible();
  await navigate(page, 'Conversations');
  await page.locator('#history-id').fill(id);
  await page.getByRole('button', {name: 'Load history', exact: true}).click();
  await expect(page.getByRole('log').locator('article')).toHaveCount(14);
  await expect(page.getByRole('log')).toContainText('Astoria');
  await page.getByLabel('Test message').fill('human');
  await page.getByRole('button', {name: 'Send message'}).click();
  await expect(page.getByRole('log').locator('article')).toHaveCount(16);
  await navigate(page, 'Human support');
  await page.getByLabel('Conversation for human support', {exact: true}).fill(id);
  await page.getByRole('button', {name: 'View support request', exact: true}).click();
  await expect(page.getByText('Status: pending · Reason: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Start support', exact: true}).click();
  await expect(page.getByRole('button', {name: 'Close support', exact: true})).toBeEnabled();
  await page.getByRole('button', {name: 'Close support', exact: true}).click();
  await expect(page.getByText('Status: closed · Reason: citizen_request', {exact: true})).toBeVisible();
  await page.getByRole('button', {name: 'Sign out', exact: true}).click();
  await expect(page.getByLabel('Password', {exact: true})).toHaveValue('');
});
// Requires the reviewed community catalog imported into the local API.
test('community catalog answers with official sources and preserves history', async ({page}) => {
  test.setTimeout(120000);
  await signIn(page);
  await navigate(page, 'Conversations');
  let conversationId = '';
  for (const message of ['topics', '1', '1.1', 'I need a job']) {
    await page.getByLabel('Test message').fill(message);
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/chat') && r.request().method() === 'POST'),
      page.getByRole('button', {name:/^Send message/}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    const result = await response.json(); conversationId = result.conversationId;
    await expect(page.getByRole('log')).toContainText(result.response);
    if (message === 'topics') expect(result.response).toContain('10. Parks');
    if (message === '1') expect(result.response).toContain('1.5');
    if (message === '1.1') {expect(result.response).toContain('Homebase');expect(result.response).toContain('https://home4.nyc.gov/');}
    if (message === 'I need a job') {expect(result.response).toContain('Workforce1');expect(result.response).toContain('https://access.nyc.gov/');}
  }
  await page.getByRole('button', {name:'Load history',exact:true}).click();
  await expect(page.getByRole('log')).toContainText('Workforce1');
  await expect(page.getByRole('log')).toContainText('Homebase');
  await navigate(page,'Sources');
  await expect(page.locator('#knowledge-material option')).toHaveCount(52);
  await page.locator('#knowledge-material').selectOption('faq-08-01');
  await expect(page.locator('#knowledge-material')).toHaveValue('faq-08-01');
  console.log('Community FAQ conversation verified: '+conversationId);
});

test('saved conversation opens from the real paginated list after reload',async ({page})=>{
  test.setTimeout(180000);
  await signIn(page);await navigate(page,'Conversations');
  await page.getByLabel('Test message').fill('topics');
  const [response]=await Promise.all([page.waitForResponse(r=>r.url().endsWith('/chat')&&r.request().method()==='POST'),page.getByRole('button',{name:/^Send message/}).click()]);
  expect(response.ok()).toBeTruthy(); const result=await response.json();
  await expect(page.getByRole('log')).toContainText(result.response);
  await page.reload();await signIn(page);await navigate(page,'Conversations');
  await Promise.all([page.waitForResponse(r=>r.url().includes('/api/conversations?')&&r.request().method()==='GET'),page.getByRole('button',{name:'Refresh conversations',exact:true}).click()]);
  await expect(page.getByText('Processing…',{exact:true})).toHaveCount(0);
  const target=page.getByRole('button',{name:'Open conversation '+result.conversationId,exact:true});
  for(let i=0;i<50 && await target.count()===0;i++) {
    const next=page.getByRole('button',{name:'Next conversations',exact:true});
    await expect(next).toBeVisible();
    await Promise.all([page.waitForResponse(r=>r.url().includes('/api/conversations?')&&r.request().method()==='GET'),next.click()]);
    await expect(page.getByText('Processing…',{exact:true})).toHaveCount(0);
  }
  await target.click();await expect(page.getByRole('log')).toContainText('10. Parks');
  await expect(page.locator('#history-id')).toHaveValue(result.conversationId);
});
