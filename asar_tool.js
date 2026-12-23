const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const BLOCK_SIZE = 4 * 1024 * 1024;

function unpack(asarPath, outDir) {
  const buf = fs.readFileSync(asarPath);
  const jsonLen = buf.readUInt32LE(12);
  const headerSize = buf.readUInt32LE(4);
  const dataOffset = 8 + headerSize;
  const header = JSON.parse(buf.slice(16, 16 + jsonLen).toString('utf8'));

  function walk(node, rel) {
    for (const name of Object.keys(node.files || {})) {
      const entry = node.files[name];
      const nextRel = rel ? path.join(rel, name) : name;
      if (entry.files) {
        fs.mkdirSync(path.join(outDir, nextRel), { recursive: true });
        walk(entry, nextRel);
      } else if (!entry.unpacked) {
        const start = dataOffset + parseInt(entry.offset, 10);
        const end = start + entry.size;
        const target = path.join(outDir, nextRel);
        fs.mkdirSync(path.dirname(target), { recursive: true });
        fs.writeFileSync(target, buf.slice(start, end));
      }
    }
  }
  walk(header, '');
  console.log('Unpacked to', outDir);
}

function calcIntegrity(filePath) {
  const data = fs.readFileSync(filePath);
  if (data.length === 0) {
    const emptyHash = crypto.createHash('sha256').update(Buffer.alloc(0)).digest('hex');
    return { algorithm: 'SHA256', hash: emptyHash, blockSize: BLOCK_SIZE, blocks: [emptyHash] };
  }
  const blocks = [];
  const hasher = crypto.createHash('sha256');
  for (let i = 0; i < data.length; i += BLOCK_SIZE) {
    const chunk = data.subarray(i, i + BLOCK_SIZE);
    blocks.push(crypto.createHash('sha256').update(chunk).digest('hex'));
    hasher.update(chunk);
  }
  return { algorithm: 'SHA256', hash: hasher.digest('hex'), blockSize: BLOCK_SIZE, blocks };
}

function pack(srcDir, outAsar) {
  const entries = [];
  function walk(dir, rel) {
    const items = fs.readdirSync(dir, { withFileTypes: true }).sort((a, b) => a.name.localeCompare(b.name));
    for (const item of items) {
      const abs = path.join(dir, item.name);
      const nextRel = rel ? rel + '/' + item.name : item.name;
      if (item.isDirectory()) {
        walk(abs, nextRel);
      } else {
        entries.push({ rel: nextRel, abs, size: fs.statSync(abs).size });
      }
    }
  }
  walk(srcDir, '');

  const root = { files: {} };
  let offset = 0;
  for (const e of entries) {
    const parts = e.rel.split('/');
    let cur = root.files;
    for (let i = 0; i < parts.length - 1; i++) {
      if (!cur[parts[i]]) cur[parts[i]] = { files: {} };
      cur = cur[parts[i]].files;
    }
    cur[parts[parts.length - 1]] = {
      size: e.size,
      offset: String(offset),
      integrity: calcIntegrity(e.abs)
    };
    offset += e.size;
  }

  const jsonBuf = Buffer.from(JSON.stringify(root), 'utf8');
  const padLen = (4 - (jsonBuf.length % 4)) % 4;
  const headerPayload = Buffer.concat([jsonBuf, Buffer.alloc(padLen)]);
  const header = Buffer.alloc(16);
  header.writeUInt32LE(4, 0);
  header.writeUInt32LE(headerPayload.length + 8, 4);
  header.writeUInt32LE(headerPayload.length + 4, 8);
  header.writeUInt32LE(jsonBuf.length, 12);

  const out = fs.openSync(outAsar, 'w');
  fs.writeSync(out, header);
  fs.writeSync(out, headerPayload);
  for (const e of entries) {
    fs.writeSync(out, fs.readFileSync(e.abs));
  }
  fs.closeSync(out);
  console.log('Packed', outAsar, 'from', entries.length, 'files');
}

const cmd = process.argv[2];
if (cmd === 'unpack') unpack(process.argv[3], process.argv[4]);
else if (cmd === 'pack') pack(process.argv[3], process.argv[4]);
