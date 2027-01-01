// 打包: node pack.mjs icon <png目录> | node pack.mjs mac <发布目录> <输出zip> <版本号> <许可证目录>
import fs from 'fs'; import path from 'path'; import zlib from 'zlib'; import { fileURLToPath } from 'url';
const here = path.join(path.dirname(fileURLToPath(import.meta.url)), '../src/Evo80Studio'), [mode, a, b, version, licenses] = process.argv.slice(2);

if (mode === 'icon') {
  const png = n => fs.readFileSync(path.join(a, n + '.png'));
  // Windows .ico
  const sizes = [16, 32, 64, 256], head = Buffer.alloc(6 + 16 * sizes.length); head.writeUInt16LE(1, 2); head.writeUInt16LE(sizes.length, 4);
  let off = head.length; const body = sizes.map((n, i) => { const d = png(n), p = 6 + 16 * i; head[p] = head[p + 1] = n & 255; head.writeUInt16LE(1, p + 4); head.writeUInt16LE(32, p + 6); head.writeUInt32LE(d.length, p + 8); head.writeUInt32LE(off, p + 12); off += d.length; return d; });
  fs.writeFileSync(path.join(here, 'icon.ico'), Buffer.concat([head, ...body]));
  // macOS .icns
  const parts = Object.entries({ ic11: 32, ic12: 64, ic07: 128, ic08: 256, ic09: 512, ic10: 1024 }).map(([t, n]) => { const d = png(n), h = Buffer.alloc(8); h.write(t); h.writeUInt32BE(d.length + 8, 4); return Buffer.concat([h, d]); });
  const h = Buffer.alloc(8); h.write('icns'); h.writeUInt32BE(8 + parts.reduce((s, p) => s + p.length, 0), 4);
  fs.writeFileSync(path.join(here, 'icon.icns'), Buffer.concat([h, ...parts]));
  console.log('icons ok');
} else {
  const app = 'EVO80 Studio.app/Contents/';
  const plist = `<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>EVO80 Studio</string>
  <key>CFBundleDisplayName</key><string>EVO80 Studio</string>
  <key>CFBundleIdentifier</key><string>local.evo80.studio</string>
  <key>CFBundleExecutable</key><string>Evo80Studio</string>
  <key>CFBundleIconFile</key><string>icon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>${version}</string>
  <key>CFBundleVersion</key><string>${version}</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSPrincipalClass</key><string>NSApplication</string>
</dict></plist>
`;
  const files = [[app + 'Info.plist', Buffer.from(plist), 0o644], [app + 'PkgInfo', Buffer.from('APPL????'), 0o644], [app + 'Resources/icon.icns', fs.readFileSync(path.join(here, 'icon.icns')), 0o644]];
  for (const f of fs.readdirSync(licenses)) files.push([app + 'Resources/licenses/' + f, fs.readFileSync(path.join(licenses, f)), 0o644]);
  for (const f of fs.readdirSync(a)) {
    const d = fs.readFileSync(path.join(a, f)); let info = '';
    if (d.readUInt32LE(0) === 0xfeedfacf) { // Mach-O: 检查架构和签名
      let p = 32, signed = false; for (let i = 0; i < d.readUInt32LE(16); i++) { if (d.readUInt32LE(p) === 0x1d) signed = true; p += d.readUInt32LE(p + 4); }
      info = ({ 0x0100000c: 'arm64', 0x01000007: 'x64' })[d.readUInt32LE(4)] + (signed ? ' signed' : ' UNSIGNED');
    } else if (d.readUInt32BE(0) === 0xcafebabe) info = 'universal';
    console.log('  ' + f, (d.length / 1048576).toFixed(1) + 'MB', info);
    files.push([app + 'MacOS/' + f, d, 0o755]);
  }
  // 自己写 zip, 以保留 macOS 的可执行权限
  const crcT = Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1; return n >>> 0; });
  const crc = d => { let c = ~0; for (const x of d) c = crcT[(c ^ x) & 255] ^ (c >>> 8); return ~c >>> 0; };
  const out = [], dir = []; let off = 0;
  for (const [name, d, modeBits] of files) {
    const n = Buffer.from(name), z = zlib.deflateRawSync(d, { level: 9 }), h = Buffer.alloc(30), c = Buffer.alloc(46);
    h.writeUInt32LE(0x04034b50, 0); h.writeUInt16LE(20, 4); h.writeUInt16LE(8, 8); h.writeUInt16LE(0x5c21, 12); h.writeUInt32LE(crc(d), 14); h.writeUInt32LE(z.length, 18); h.writeUInt32LE(d.length, 22); h.writeUInt16LE(n.length, 26);
    c.writeUInt32LE(0x02014b50, 0); c.writeUInt16LE(0x031e, 4); h.copy(c, 6, 4, 30); c.writeUInt32LE(((0o100000 | modeBits) << 16) >>> 0, 38); c.writeUInt32LE(off, 42);
    out.push(h, n, z); dir.push(c, n); off += 30 + n.length + z.length;
  }
  const size = dir.reduce((s, x) => s + x.length, 0), e = Buffer.alloc(22); e.writeUInt32LE(0x06054b50, 0); e.writeUInt16LE(files.length, 8); e.writeUInt16LE(files.length, 10); e.writeUInt32LE(size, 12); e.writeUInt32LE(off, 16);
  fs.writeFileSync(b, Buffer.concat([...out, ...dir, e])); console.log(path.basename(b), (fs.statSync(b).size / 1048576).toFixed(1) + 'MB');
}
