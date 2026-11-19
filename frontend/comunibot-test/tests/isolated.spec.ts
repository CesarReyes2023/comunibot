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
  await page.getByLabel('Username', {exact: true}).fill(username);
  await page.getByLabel('Password', {exact: true}).fill(password);
  await page.getByRole('button', {name: 'Sign in', exact: true}).click();
  await expect(page.getByRole('heading', {name: 'Overview', exact: true})).toBeVisible();
  const navigate = async (name: string) => page.getByRole('navigation').getByRole('button', {name, exact: true}).click();
  await navigate('Sources');
  const title = `Fuente sintética aislada ${Date.now()}`;
  await page.getByLabel('Source title').fill(title);
  await page.getByLabel('Source URL').fill('https://example.org/source');
  await page.getByLabel('Institutional recipient').fill('Destinatario sintético de prueba');
  await page.getByLabel('Official contact channel').fill('https://example.org/contact');
  await page.getByLabel('Review again by').fill(new Date(Date.now() + 86400000 * 7).toISOString().slice(0, 10));
  await page.getByLabel('Guidance shown to the citizen').fill('Orientación sintética para probar el panel, no aplicable a ciudadanos.');
  await page.getByRole('button', {name: 'Save pending source', exact: true}).click();
  await expect(page.getByText('Source saved, pending human review.', {exact: true})).toBeVisible();
  await expect(page.getByRole('button', {name: 'Approve source', exact: true})).toBeDisabled();
  await page.getByLabel('I have reviewed the source, its validity, guidance and recipient.').check();
  await page.getByRole('button', {name: 'Approve source', exact: true}).click();
  await expect(page.getByText('Source approved. New responses may use it while it remains valid.', {exact: true})).toBeVisible();
  await navigate('Conversations');
  let conversationId = '';
  for (const message of ['basura', 'Queens', 'Astoria', '31st Ave y 35th St', '2026-01-15', 'confirmar']) {
    await page.getByLabel('Test message').fill(message);
    const [response] = await Promise.all([
      page.waitForResponse(r => r.url().endsWith('/chat') && r.request().method() === 'POST'),
      page.getByRole('button', {name: 'Send message'}).click()
    ]);
    expect(response.ok()).toBeTruthy();
    const result = await response.json(); conversationId = result.conversationId;
    await expect(page.getByRole('log')).toContainText(result.response);
  }
  await expect(page.getByRole('log')).toContainText('Destinatario sintético de prueba');
  await navigate('Draft reviews');
  await page.getByLabel('Conversation to review').fill(conversationId);
  await page.getByRole('button', {name: 'Load draft for review'}).click();
  await expect(page.getByRole('button', {name: 'Approve local test'})).toBeDisabled();
  await page.getByLabel('I reviewed the full text and confirm this is a local test without sending.').check();
  await page.getByRole('button', {name: 'Approve local test'}).click();
  await expect(page.getByText('Status: approved · Local approval valid', {exact: true})).toBeVisible();
  await navigate('Sources');
  await page.getByLabel('I have reviewed the source, its validity, guidance and recipient.').check();
  await page.getByRole('button', {name: 'Withdraw source', exact: true}).click();
  await expect(page.getByText('Source withdrawn from new responses.', {exact: true})).toBeVisible();
  await navigate('Draft reviews');
  await page.getByRole('button', {name: 'Load draft for review'}).click();
  await expect(page.getByText('Status: approved · No valid local approval', {exact: true})).toBeVisible();
  await page.getByLabel('I reviewed the full text and confirm this is a local test without sending.').check();
  await page.getByRole('button', {name: 'Revoke local approval'}).click();
  await expect(page.getByText('Status: revoked · No valid local approval', {exact: true})).toBeVisible();
  await navigate('Outbox');
  await page.getByLabel('Processed inbox entry ID').fill(inboxId);
  await page.getByRole('button', {name: 'Prepare acknowledgement', exact: true}).click();
  await expect(page.getByText('Pending review', {exact: true})).toBeVisible();
  const outboxId = await page.getByLabel('Existing acknowledgement ID (outbox)').inputValue();
  await page.getByRole('button', {name: 'Approve acknowledgement', exact: true}).click();
  await expect(page.getByText('Approved · not sent', {exact: true})).toBeVisible();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', {name: 'Cancel acknowledgement', exact: true}).click();
  await expect(page.getByText('Cancelled', {exact: true})).toBeVisible();
  await page.getByLabel('Existing acknowledgement ID (outbox)').fill(outboxId);
  await page.getByRole('button', {name: 'View acknowledgement', exact: true}).click();
  await expect(page.getByRole('button', {name: 'Approve acknowledgement', exact: true})).toBeDisabled();
  await expect(page.getByRole('button', {name: 'Cancel acknowledgement', exact: true})).toBeDisabled();
});
