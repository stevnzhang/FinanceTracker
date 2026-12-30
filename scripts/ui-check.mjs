// Screenshots app pages at iPhone and desktop size from a throwaway copy of the app filled with the test ledger
// Usage: node scripts/ui-check.mjs [--phone|--desktop] [--empty] [--click "<text>" ...] inbox transactions accounts/<id> home ...
import { spawn, spawnSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import fs from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';

const root = path.resolve(import.meta.dirname, '..');
const PASSWORD = 'secret123';
const LAYOUTS = {
  phone: { width: 440, height: 956, deviceScaleFactor: 3, mobile: true }, // iPhone 16 Pro Max
  desktop: { width: 2560, height: 1440, deviceScaleFactor: 1, mobile: false },
};
const CHROME = ['C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'];

const args = process.argv.slice(2);
// Pages are given without a leading slash, which Git Bash would turn into a file path
// Each --click presses the first visible tab, menu item, button or link (in that order) whose text or label starts with it, in order, before the screenshot
// Each --key presses one key, such as n or ?, in order with the clicks
// Each --swipe drags the row found the same way as for --click to the left, in order with them
const STEP_FLAGS = ['--click', '--key', '--swipe'];
// --empty leaves out the sample data, for a screen's empty state
const steps = args.flatMap((a, i) => STEP_FLAGS.includes(a) ? [{ kind: a, value: args[i + 1] }] : []);
const routes = args.filter((a, i) => !a.startsWith('--') && !STEP_FLAGS.includes(args[i - 1])).map(a => a === 'home' ? '/' : '/' + a.replace(/^\/+/, ''));
const layouts = args.includes('--phone') ? ['phone'] : args.includes('--desktop') ? ['desktop'] : ['phone', 'desktop'];
if (!routes.length) fail('Give at least one page, e.g. node scripts/ui-check.mjs inbox');

const work = fs.mkdtempSync(path.join(os.tmpdir(), 'ft-ui-check-'));
const dbName = `ui_check_${Date.now()}`;
const cleanups = [];
let problems = 0;

function fail(message) { console.error(message); process.exit(1); }

function run(command, commandArgs, options = {}) {
  const result = spawnSync(command, commandArgs, { cwd: root, encoding: 'utf8', ...options });
  if (result.status !== 0) throw new Error(`${command} ${commandArgs.join(' ')} failed:\n${(result.stderr || result.stdout || '').slice(-2000)}`);
  return result.stdout;
}

function newestFile(dir) {
  let newest = 0;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true, recursive: true })) {
    if (entry.isFile()) newest = Math.max(newest, fs.statSync(path.join(entry.parentPath, entry.name)).mtimeMs);
  }
  return newest;
}

function freePort() {
  return new Promise(resolve => {
    const server = net.createServer().listen(0, '127.0.0.1', () => { const { port } = server.address(); server.close(() => resolve(port)); });
  });
}

function dbPassword() {
  const line = fs.readFileSync(path.join(root, '.env'), 'utf8').split(/\r?\n/).find(l => l.startsWith('POSTGRES_PASSWORD='));
  if (!line) throw new Error('POSTGRES_PASSWORD is missing from .env');
  return line.slice('POSTGRES_PASSWORD='.length).trim();
}

function psql(sql) {
  run('docker', ['compose', '--profile', 'test', 'exec', '-T', 'testdb', 'psql', '-U', 'financetracker', '-d', 'postgres', '-v', 'ON_ERROR_STOP=1', '-c', sql]);
}

async function startApi(port) {
  run('dotnet', ['build', 'backend/src/FinanceTracker.Api', '--nologo', '-v', 'q']);
  const dll = path.join(root, 'backend/src/FinanceTracker.Api/bin/Debug/net10.0/FinanceTracker.Api.dll');
  const env = {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Development',
    ASPNETCORE_WEBROOT: path.join(root, 'frontend/dist'),
    ConnectionStrings__Default: `Host=127.0.0.1;Port=5433;Database=${dbName};Username=financetracker;Password=${dbPassword()}`,
    DataProtection__KeysPath: path.join(work, 'keys'),
  };
  // Starting once applies the migrations; the password command needs the tables
  const reset = spawnSync('dotnet', [dll, 'reset-password'], { env, input: `${PASSWORD}\n${PASSWORD}\n`, encoding: 'utf8' });
  if (reset.status !== 0) throw new Error(`reset-password failed:\n${reset.stderr || reset.stdout}`);

  const log = fs.openSync(path.join(work, 'api.log'), 'w');
  const api = spawn('dotnet', [dll, '--urls', `http://localhost:${port}`], { env, stdio: ['ignore', log, log] });
  cleanups.push(() => api.kill());
  for (let i = 0; i < 120; i++) {
    if (api.exitCode !== null) break;
    try { if ((await fetch(`http://localhost:${port}/api/health`)).ok) return; } catch { /* not up yet */ }
    await sleep(500);
  }
  throw new Error(`The app did not start; its log is ${path.join(work, 'api.log')}`);
}

// Signs in and fills the throwaway database with the test ledger, shifted so it ends a few days ago
async function seed(base) {
  const signIn = await fetch(`${base}/api/auth/sign-in`, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ password: PASSWORD, keepSignedIn: false }) });
  if (!signIn.ok) throw new Error(`Sign-in failed with ${signIn.status}`);
  const cookie = signIn.headers.getSetCookie().map(c => c.split(';')[0]).join('; ');
  const session = cookie.split('=').slice(1).join('=');

  if (args.includes('--empty')) return session;

  async function api(method, url, body) {
    const isForm = body instanceof FormData;
    const response = await fetch(`${base}/api${url}`, {
      method, headers: { cookie, ...(isForm || !body ? {} : { 'content-type': 'application/json' }) },
      body: isForm ? body : body && JSON.stringify(body),
    });
    if (!response.ok) throw new Error(`${method} ${url} failed with ${response.status}: ${(await response.text()).slice(0, 500)}`);
    return response.status === 204 ? null : response.json();
  }

  const end = new Date(); end.setDate(end.getDate() - 4);
  const shift = Math.round((end - new Date('2027-01-25')) / 86400000);
  const day = iso => { const d = new Date(iso); d.setDate(d.getDate() + shift); return d.toISOString().slice(0, 10); };
  const daysAgo = n => { const d = new Date(); d.setDate(d.getDate() - n); return d.toISOString().slice(0, 10); };

  // Seven months of history before the ledger, so Home has a usual to compare with
  const monthStart = back => { const d = new Date(); return new Date(Date.UTC(d.getFullYear(), d.getMonth() - back, 1)); };
  const past = (back, date) => { const d = monthStart(back); d.setUTCDate(date); return d.toISOString().slice(0, 10); };
  const opening = past(7, 1);

  const account = async (name, type, accountClass, openingBalance, countsAsSaving = false) => {
    const id = randomUUID();
    await api('POST', '/accounts', {
      id, name, type, class: accountClass, institution: null, currency: 'USD', countsAsSaving, manualOnly: false,
      trackedBy: 'Transactions', openingBalance, openingDate: opening, lastFour: null,
    });
    return id;
  };
  const checking = await account('Checking', 'Checking', 'Asset', 2000);
  const savings = await account('Savings', 'Savings', 'Asset', 5000, true);
  const visa = await account('Visa', 'CreditCard', 'Liability', -150);

  const existing = await api('GET', '/categories');
  const category = async (name, icon, kind = 'Expense', isFixed = false) => {
    const found = existing.find(c => c.name === name);
    if (found) return found.id;
    const id = randomUUID();
    await api('POST', '/categories', { id, name, icon, kind, isFixed });
    return id;
  };
  const c = {
    paycheck: await category('Paycheck', 'paycheck', 'Income'),
    rent: await category('Rent', 'rent', 'Expense', true),
    restaurants: await category('Restaurants', 'restaurants'),
    shopping: await category('Shopping', 'shopping'),
    cash: await category('Cash spending', 'cash'),
    travel: await category('Travel', 'travel'),
    groceries: await category('Groceries', 'groceries'),
    subscriptions: await category('Subscriptions', 'subscriptions', 'Expense', true),
  };

  const payee = async (name, defaultCategoryId = null) => {
    const id = randomUUID();
    await api('POST', '/payees', { id, name, defaultCategoryId });
    return id;
  };
  const p = {
    employer: await payee('Employer', c.paycheck), landlord: await payee('Landlord', c.rent), bistro: await payee('Bistro', c.restaurants),
    alex: await payee('Alex', c.restaurants), clothing: await payee('Clothing Store', c.shopping), atm: await payee('ATM', c.cash),
    ramen: await payee('Tokyo Ramen', c.travel), netflix: await payee('Netflix', c.subscriptions),
  };

  const spend = (accountId, date, payeeId, categoryId, amount, original = null) => api('POST', '/transactions', {
    id: randomUUID(), accountId, date: day(date), amount, payeeId, notes: null,
    originalAmount: original?.[0] ?? null, originalCurrency: original?.[1] ?? null, lines: [{ categoryId, amount }],
  });
  await spend(checking, '2027-01-02', p.landlord, c.rent, -1800);
  await spend(checking, '2027-01-05', p.employer, c.paycheck, 3000);
  await spend(visa, '2027-01-10', p.bistro, c.restaurants, -120);
  await spend(checking, '2027-01-11', p.alex, c.restaurants, 60);
  await spend(visa, '2027-01-12', p.clothing, c.shopping, -80);
  await spend(checking, '2027-01-18', p.atm, c.cash, -40);
  await spend(checking, '2027-01-20', p.employer, c.paycheck, 3000);
  await spend(visa, '2027-01-20', p.clothing, c.shopping, 30);
  const ramen = await spend(visa, '2027-01-22', p.ramen, c.travel, -25.4, [-3700, 'JPY']);
  const tags = [];
  for (const [color, name] of ['Trip', 'Birthday', 'Reimbursable'].entries()) tags.push((await api('POST', '/tags', { id: randomUUID(), name, color: color + 1 })).id);
  await api('POST', '/transactions/tags', { ids: [ramen.id], tagIds: tags });
  const history = (accountId, date, payeeId, categoryId, amount) => api('POST', '/transactions', {
    id: randomUUID(), accountId, date, amount, payeeId, notes: null, originalAmount: null, originalCurrency: null, lines: [{ categoryId, amount }],
  });
  for (let back = 7; back >= 1; back--) {
    await history(checking, past(back, 1), p.landlord, c.rent, -1800);
    await history(checking, past(back, 5), p.employer, c.paycheck, 6000);
    await history(visa, past(back, 8), p.bistro, c.restaurants, -(90 + back * 17));
    await history(visa, past(back, 17), p.clothing, c.shopping, -(140 - back * 12.5));
    await history(visa, past(back, 26), p.ramen, c.travel, -(30 + (back % 3) * 60));
  }
  // Repeating charges up to today for Recurring, some due soon: a subscription, a utility bill that varies, a weekly fee and two monthly transfers
  const power = await payee('City Power', c.rent), gym = await payee('Gym', c.subscriptions);
  const soon = new Date(); soon.setDate(soon.getDate() + 3);
  for (let back = 6; back >= 0; back--) {
    const on = date => past(back, Math.min(date, 28));
    if (on(12) <= daysAgo(0)) await history(visa, on(12), p.netflix, c.subscriptions, -15.49);
    if (on(soon.getDate()) <= daysAgo(0)) await history(checking, on(soon.getDate()), power, c.rent, -(60 + (back % 3) * 17.35));
    for (const [to, date, amount] of [[savings, 15, 400], [visa, 22, 250]])
      if (on(date) <= daysAgo(0)) await api('POST', '/transfers', { id: randomUUID(), fromAccountId: checking, toAccountId: to, date: on(date), amount, notes: null });
  }
  for (let week = 4; week >= 0; week--) await history(checking, daysAgo(week * 7 + 2), gym, c.subscriptions, -12);
  // Limits to see Home's three states: over, left and nothing spent yet
  for (const [id, amount] of [[c.restaurants, 100], [c.shopping, 200], [c.groceries, 300]]) await api('PUT', `/budgets/${id}`, { amount });
  const transfer = (from, to, date, amount) => api('POST', '/transfers', { id: randomUUID(), fromAccountId: from, toAccountId: to, date: day(date), amount, notes: null });
  await transfer(checking, savings, '2027-01-16', 500);
  await transfer(checking, visa, '2027-01-25', 200);

  // A made-up bank file so the Inbox has rows to review, a usual category and a possible duplicate
  const csv = [
    'Date,Description,Amount',
    `${daysAgo(3)},SQ *BLUE BOTTLE COFFEE 0423,-6.50`,
    `${daysAgo(9)},SQ *BLUE BOTTLE COFFEE 0423,-7.25`,
    `${daysAgo(15)},SQ *BLUE BOTTLE COFFEE 0118,-5.75`,
    `${daysAgo(3)},TRADER JOE'S #552,-54.20`,
    `${daysAgo(2)},NETFLIX.COM,-15.49`,
    `${daysAgo(2)},EMPLOYER PAYROLL,3000.00`,
    `${day('2027-01-18')},ATM WITHDRAWAL 1123,-40.00`,
    `${daysAgo(1)},ONLINE TRANSFER TO SAVINGS,-250.00`,
  ].join('\r\n');
  const form = new FormData();
  form.append('files', new Blob([csv], { type: 'text/csv' }), 'checking.csv');
  form.append('mappings', JSON.stringify([{ fileName: 'checking.csv', accountId: checking, roles: ['Date', 'Description', 'Amount'], purchasesPositive: false, dateLayout: 'yyyy-MM-dd' }]));
  await api('POST', '/imports', form);
  return session;
}

// Minimal Chrome DevTools Protocol client over one page
async function openBrowser() {
  const exe = CHROME.find(p => fs.existsSync(p));
  if (!exe) throw new Error('Chrome or Edge was not found');
  const profile = path.join(work, 'chrome');
  const chrome = spawn(exe, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profile}`, '--no-first-run', '--hide-scrollbars', 'about:blank'], { stdio: 'ignore' });
  cleanups.push(() => { chrome.kill(); fs.rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); });
  const portFile = path.join(profile, 'DevToolsActivePort');
  for (let i = 0; i < 60 && !fs.existsSync(portFile); i++) await sleep(250);
  const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
  const page = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t => t.type === 'page');
  const ws = new WebSocket(page.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
  let nextId = 0;
  const pending = new Map();
  const listeners = [];
  ws.onmessage = ({ data }) => {
    const message = JSON.parse(data);
    if (message.id && pending.has(message.id)) {
      const { resolve, reject } = pending.get(message.id);
      pending.delete(message.id);
      message.error ? reject(new Error(message.error.message)) : resolve(message.result);
    } else if (message.method) listeners.forEach(l => l(message));
  };
  const send = (method, params = {}) => new Promise((resolve, reject) => {
    const id = ++nextId;
    pending.set(id, { resolve, reject });
    ws.send(JSON.stringify({ id, method, params }));
  });
  return { send, on: l => listeners.push(l) };
}

// A key press on whatever has the focus, as a person types it
async function press(browser, key) {
  // The browser's own handling, such as Esc closing a dialog, goes by the key code
  const windowsVirtualKeyCode = { Escape: 27, Enter: 13, Tab: 9 }[key];
  for (const type of ['keyDown', 'keyUp']) await browser.send('Input.dispatchKeyEvent', { type, key, windowsVirtualKeyCode, text: type === 'keyDown' && key.length === 1 ? key : undefined });
  await sleep(500);
}

// A real pointer press and release, as a person clicks, so menus and focus behave as in use
async function click(browser, text, errors, dragX = 0) {
  // While a dialog is open only what's in the topmost one can be pressed, as for a person
  const find = `(() => { const t = ${JSON.stringify(text)}; const scope = [...document.querySelectorAll('dialog[open]')].pop() ?? document;
    const el = ['[role=tab]', '[role=menuitem]', '[role=option]', 'button', 'a'].flatMap(q => [...scope.querySelectorAll(q)])
    .find(e => e.offsetParent !== null && (e.textContent.trim().startsWith(t) || (e.getAttribute('aria-label') ?? '').startsWith(t)));
    if (!el) return null; el.scrollIntoView({ block: 'center' }); const r = el.getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2 }; })()`;
  const { result } = await browser.send('Runtime.evaluate', { expression: find, returnByValue: true });
  if (!result.value) return errors.push(`nothing to click reads "${text}"`);
  const { x, y } = result.value;
  await browser.send('Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', clickCount: 1 });
  if (dragX) for (const part of [0.5, 1]) await browser.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: x + dragX * part, y, button: 'left', buttons: 1 });
  await browser.send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: x + dragX, y, button: 'left', clickCount: 1 });
  await sleep(dragX ? 1500 : 500);
}

async function screenshot(browser, base, route, layout, errors) {
  const metrics = LAYOUTS[layout];
  await browser.send('Emulation.setDeviceMetricsOverride', metrics);
  await browser.send('Emulation.setTouchEmulationEnabled', { enabled: metrics.mobile });
  const inFlight = new Set();
  let lastActivity = Date.now();
  const track = m => {
    // The live-updates connection stays open for as long as the page does
    if (m.method === 'Network.requestWillBeSent' && m.params.type !== 'EventSource') { inFlight.add(m.params.requestId); lastActivity = Date.now(); }
    if (m.method === 'Network.loadingFinished' || m.method === 'Network.loadingFailed') { inFlight.delete(m.params.requestId); lastActivity = Date.now(); }
  };
  browser.on(track);
  await browser.send('Page.navigate', { url: base + route });
  const started = Date.now();
  while (Date.now() - started < 15000 && (inFlight.size > 0 || Date.now() - lastActivity < 800)) await sleep(100);
  await sleep(300); // lets transitions finish
  for (const step of steps) await (step.kind === '--key' ? press(browser, step.value) : click(browser, step.value, errors, step.kind === '--swipe' ? -200 : 0));
  const { data } = await browser.send('Page.captureScreenshot', { format: 'png' });
  const file = path.join(work, `${route.replace(/\W+/g, '-').replace(/^-|-$/g, '') || 'home'}-${layout}.png`);
  fs.writeFileSync(file, Buffer.from(data, 'base64'));
  console.log(file);
  for (const e of errors.splice(0)) { problems++; console.log(`  error on ${route} (${layout}): ${e}`); }
}

try {
  const port = await freePort();
  const base = `http://localhost:${port}`;
  run('docker', ['compose', '--profile', 'test', 'up', '-d', '--wait', 'testdb']);
  psql(`CREATE DATABASE ${dbName}`);
  cleanups.push(() => psql(`DROP DATABASE IF EXISTS ${dbName} WITH (FORCE)`));

  const dist = path.join(root, 'frontend/dist/index.html');
  if (!fs.existsSync(dist) || newestFile(path.join(root, 'frontend/src')) > fs.statSync(dist).mtimeMs) {
    run('npm run build', [], { cwd: path.join(root, 'frontend'), shell: true });
  }

  await startApi(port);
  const session = await seed(base);

  const browser = await openBrowser();
  const errors = [];
  browser.on(m => {
    if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description?.split('\n')[0] ?? m.params.exceptionDetails.text);
    if (m.method === 'Runtime.consoleAPICalled' && m.params.type === 'error') errors.push(m.params.args.map(a => a.value ?? a.description).join(' '));
    if (m.method === 'Network.responseReceived' && m.params.response.status >= 400) errors.push(`${m.params.response.status} ${new URL(m.params.response.url).pathname}`);
  });
  await browser.send('Page.enable');
  await browser.send('Runtime.enable');
  await browser.send('Network.enable');
  await browser.send('Network.setCookie', { name: 'ft_session', value: session, url: base, httpOnly: true, secure: true, sameSite: 'Strict' });
  for (const route of routes) for (const layout of layouts) await screenshot(browser, base, route, layout, errors);
} catch (error) {
  problems++;
  console.error(error.message);
} finally {
  for (const cleanup of cleanups.reverse()) { try { cleanup(); } catch (e) { console.error(`Cleanup: ${e.message}`); } }
}
process.exit(problems ? 1 : 0);
