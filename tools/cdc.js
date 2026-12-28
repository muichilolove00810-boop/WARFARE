// cuts a file where its own content says so, so that inserted data only changes the pieces around it
const fs = require('fs'), G = new Uint32Array(256); let s = 0x9e3779b9; for (let i = 0; i < 256; i++) { s ^= s << 13; s ^= s >>> 17; s ^= s << 5; G[i] = s >>> 0; }
module.exports = function* (file, avgBits = 22, MIN = 1 << 20, MAX = 24 << 20) {
	const size = fs.statSync(file).size, fd = fs.openSync(file), buf = Buffer.alloc(MAX), M = (2 ** avgBits - 1) << (32 - avgBits);
	try { for (let o = 0; o < size;) { const n = fs.readSync(fd, buf, 0, Math.min(MAX, size - o), o); let e = n, h = 0; for (let i = Math.max(0, MIN - 64); i < n; i++) { h = (h << 1) + G[buf[i]] | 0; if (i >= MIN && (h & M) === 0) { e = i + 1; break; } } yield Buffer.from(buf.subarray(0, e)); o += e; } } finally { fs.closeSync(fd); }
};
if (require.main === module) { const c = require('crypto'), set = new Set(), [a, b] = process.argv.slice(2), H = x => c.createHash('sha1').update(x).digest('hex'); let n = 0, nw = 0, t = 0; for (const x of module.exports(a)) set.add(H(x)); for (const x of module.exports(b)) { n++; t += x.length; if (!set.has(H(x))) nw += x.length; } console.log(`${n} pieces, ${(t / 1e6) | 0} MB, changed ${(nw / 1e6) | 0} MB`); }
