const { chromium } = require('playwright'), fs = require('fs'), http = require('http'), path = require('path');
fs.mkdirSync('shots', { recursive: true });
const root = path.resolve('site');
http.createServer((q, r) => {
  const f = path.join(root, decodeURIComponent(q.url.split('?')[0]).replace(/\/$/, '/index.html'));
  if (!f.startsWith(root) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'Content-Type': { '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json' }[path.extname(f)] || 'application/octet-stream', 'Content-Length': fs.statSync(f).size });
  fs.createReadStream(f).pipe(r);
}).listen(8124);
const T = Date.now(), say = (...a) => console.log(((Date.now() - T) / 1000 | 0) + 's', ...a), wait = ms => new Promise(r => setTimeout(r, ms));

async function open(name) {
  const b = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--disable-background-timer-throttling', '--disable-renderer-backgrounding'] });
  const p = await b.newPage({ viewport: { width: 400, height: 200 } });
  const me = { name, p, map: false, joined: '' };
  p.on('console', m => {
    const x = m.text().trim();
    if (/map frame 1 /.test(x)) me.map = true;
    if (/\[Network\] joined/.test(x)) me.joined = x;
    if (/ModTest|\[Network\]|xception|StartGame|refused|ignored/.test(x)) say(name, x.slice(0, 420));
  });
  p.on('pageerror', e => say(name, 'PAGEERROR', String(e).slice(0, 300)));
  await p.goto('http://127.0.0.1:8124/');
  await p.waitForSelector('#play:enabled');
  await p.click('#play');
  me.send = async line => { await p.evaluate(l => uni.SendMessage('GillaMods', 'Test', l), line); };
  me.until = async (what, secs) => { for (let i = 0; i < secs * 2; i++) { if (what()) return true; await wait(500); } return false; };
  me.shot = n => p.screenshot({ path: 'shots/' + n + '-' + name + '.png', timeout: 60000 }).catch(e => say(name, 'no shot'));
  return me;
}

(async () => {
  const code = 'T' + String(Math.floor(Math.random() * 90000) + 10000);
  const a = await open('A');
  say('A map', await a.until(() => a.map, 300));
  const b = await open('B');
  say('B map', await b.until(() => b.map, 300));
  for (const x of [a, b]) {
    await wait(8000);
    x.joined = '';
    for (const k of code) { await x.p.evaluate(k => uni.SendMessage('Key ' + k, 'Click'), k); await wait(400); }
    await x.p.evaluate(() => uni.SendMessage('Key ENTER', 'Click'));
    say(x.name, 'joined', await x.until(() => x.joined, 90));
  }
  await wait(12000);
  const both = async line => { say('---', line); await a.send(line); await wait(7000); await b.send('look'); await wait(2500); };
  await a.send('look'); await b.send('look'); await wait(3000);
  await both('spawn crate');
  await both('spawn dummy');
  await both('spawn egg');
  await both('size 2');
  await a.shot('giant');
  await both('paint');
  await both('launch 14');
  await both('bring');
  await both('size 1');
  await both('mysize 0.3');
  await a.send('orbit 1'); await wait(4000); await b.send('look'); await wait(3000); await b.send('look'); await wait(2000); await a.send('orbit 0');
  await both('party');
  await both('clear');
  say('--- room 1'); await a.send('room 1'); await wait(45000); await a.send('look'); await b.send('look'); await wait(3000);
  await both('mode 1');
  await both('start');
  await wait(8000); await a.send('look'); await b.send('look'); await wait(3000);
  await a.shot('end'); await b.shot('end');
  process.exit(0);
})().catch(e => { console.log('FAILED', e); process.exit(1); });
