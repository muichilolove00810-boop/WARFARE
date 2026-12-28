// node release.js <gameDir> <version> "notes" [--github]
// makes the signed list of all files and the store of pieces the file site serves; --github uploads what is new as a release
const fs = require('fs'), path = require('path'), crypto = require('crypto'), zlib = require('zlib'), { execFileSync } = require('child_process');
const [dir, version, notes = ''] = process.argv.slice(2), gh = process.argv.includes('--github'), H = __dirname, ST = path.join(H, 'store'), OUT = path.join(H, 'out'), CH = 64 << 20;
const cfg = JSON.parse(fs.readFileSync(path.join(H, 'config.json'), 'utf8')); fs.mkdirSync(ST, { recursive: true }); fs.mkdirSync(OUT, { recursive: true });
const sha = b => crypto.createHash('sha256').update(b).digest('hex'), pub = path.join(H, 'published.json'), known = fs.existsSync(pub) ? JSON.parse(fs.readFileSync(pub, 'utf8')) : {}, tag = 'v' + version;
const skip = p => /(^|\/)Saved(\/|$)|\.pdb$|(^|\/)Manifest_|\.old$|\.new$|\.log$|^version\.json$/i.test(p), files = []; let raw = 0;
(function walk(d, r) { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = r ? r + '/' + e.name : e.name; if (skip(p)) continue; if (e.isDirectory()) walk(path.join(d, e.name), p); else files.push(p); } })(dir, '');
const list = { version, notes, repo: cfg.repo, files: [] }, all = new Map();
for (const p of files.sort()) {
	const f = path.join(dir, p), size = fs.statSync(f).size, fd = fs.openSync(f), h = crypto.createHash('sha256'), chunks = [];
	for (let o = 0; o < size; o += CH) { const b = Buffer.alloc(Math.min(CH, size - o)); fs.readSync(fd, b, 0, b.length, o); h.update(b); const k = sha(b), q = path.join(ST, k); let m = known[k] || all.get(k); if (!m || !fs.existsSync(q)) { const g = zlib.gzipSync(b, { level: 4 }), z = g.length < b.length * .93; if (!m) m = { t: tag, z, s: z ? g.length : b.length }; fs.writeFileSync(q, m.z ? g : b); m.s = fs.statSync(q).size; } all.set(k, m); chunks.push({ h: k, n: b.length, s: m.s, z: m.z, t: m.t }); }
	fs.closeSync(fd); raw += size; list.files.push({ p, size, sha: h.digest('hex'), chunks });
}
const j = Buffer.from(JSON.stringify(list)); fs.writeFileSync(path.join(OUT, 'manifest.json'), j); fs.writeFileSync(path.join(OUT, 'manifest.sig'), crypto.sign('sha256', j, fs.readFileSync(path.join(H, 'key.pem')))); fs.copyFileSync(path.join(OUT, 'manifest.json'), path.join(dir, 'version.json'));
const fresh = [...all].filter(([k]) => !known[k]); console.log(`${version}: ${files.length} files ${(raw / 1e6).toFixed(0)} MB, pieces ${all.size}, new ${fresh.length} (${(fresh.reduce((a, [, m]) => a + m.s, 0) / 1e6).toFixed(0)} MB)`);
for (const f of fs.readdirSync(ST)) if (!all.has(f)) fs.rmSync(path.join(ST, f));	// pieces of older versions
if (gh) {
	const run = (...a) => execFileSync('gh', a, { stdio: ['ignore', 'pipe', 'inherit'] }).toString(), R = ['-R', cfg.repo]; try { run('release', 'view', tag, ...R); } catch { run('release', 'create', tag, ...R, '--draft', '--title', 'WARFARE ' + version, '--notes', notes || version); }
	const on = new Set(JSON.parse(run('release', 'view', tag, ...R, '--json', 'assets')).assets.map(a => a.name)), up = path.join(OUT, 'up'); fs.rmSync(up, { recursive: true, force: true }); fs.mkdirSync(up); const L = [];
	for (const [k] of fresh) if (!on.has(k + '.bin')) { const u = path.join(up, k + '.bin'); fs.linkSync(path.join(ST, k), u); L.push(u); } for (const f of ['manifest.json', 'manifest.sig']) L.push(path.join(OUT, f)); const z = path.join(OUT, 'zip', 'WARFARE'), Z = path.join(OUT, 'WARFARE_Setup.zip'); fs.rmSync(path.join(OUT, 'zip'), { recursive: true, force: true }); fs.mkdirSync(z, { recursive: true }); fs.copyFileSync(path.join(dir, 'WARFARE_Start.exe'), path.join(z, 'WARFARE_Start.exe')); fs.writeFileSync(path.join(z, 'update.json'), JSON.stringify(['https://github.com/' + cfg.repo + '/releases/latest/download/']));
	execFileSync('powershell', ['-NoProfile', '-Command', `Compress-Archive -Force -Path '${z}' -DestinationPath '${Z}'`]); L.push(Z);
	for (let i = 0; i < L.length; i += 4) { run('release', 'upload', tag, ...R, '--clobber', ...L.slice(i, i + 4)); console.log(`uploaded ${Math.min(i + 4, L.length)}/${L.length}`); }
	run('release', 'edit', tag, ...R, '--draft=false', '--latest'); for (const [k, m] of fresh) known[k] = m; fs.writeFileSync(pub, JSON.stringify(known)); console.log('published ' + tag);
}
// what the "내 작품" page shows
if (cfg.site && fs.existsSync(cfg.site)) { const d = new Date(), z = n => String(n).padStart(2, '0'), { site, ...w } = cfg; let n = 0; while (fs.existsSync(path.join(site, n + '.jpg'))) n++; fs.writeFileSync(path.join(site, 'work.json'), JSON.stringify({ ...w, version, notes, date: `${d.getFullYear()}-${z(d.getMonth() + 1)}-${z(d.getDate())}`, size: raw, shots: n, folder: 'WARFARE', starter: 'WARFARE_Start.exe', store: ST }, null, '\t')); console.log('site page updated'); }
