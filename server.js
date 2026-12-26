const http = require('node:http');
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const os = require('node:os');
const { spawn } = require('node:child_process');

const ROOT = __dirname;
const PUBLIC_DIR = path.join(ROOT, 'public');
const CONFIG_PATH = path.join(ROOT, 'config.json');
const HELPER_PATH = path.join(ROOT, 'helper.exe');
const STREAM_TOKEN = crypto.randomBytes(18).toString('hex');

let config = { port: 8765, pin: '' };
try {
  config = { ...config, ...JSON.parse(fs.readFileSync(CONFIG_PATH, 'utf8')) };
} catch {}

// ---- Persistent JSON Helper Worker (Input & Audio) ----
function createJsonHelperWorker(timeoutMs = 3000, lazy = false) {
  let proc = null;
  let buf = '';
  let counter = 0;
  const pending = new Map();

  function start() {
    if (proc) return;
    proc = spawn(HELPER_PATH, [], { stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true });
    proc.stdout.setEncoding('utf8');
    proc.stdout.on('data', (chunk) => {
      buf += chunk;
      let idx;
      while ((idx = buf.indexOf('\n')) !== -1) {
        const line = buf.slice(0, idx).trim();
        buf = buf.slice(idx + 1);
        if (!line) continue;
        try {
          const msg = JSON.parse(line);
          if (msg.id && pending.has(msg.id)) {
            const { resolve } = pending.get(msg.id);
            pending.delete(msg.id);
            resolve(msg);
          }
        } catch {}
      }
    });
    proc.on('exit', () => {
      proc = null;
      buf = '';
      for (const [, p] of pending) p.resolve({ ok: false, error: 'Helper exited' });
      pending.clear();
      setTimeout(start, 400);
    });
  }

  function send(payload, wait = true) {
    if (!proc) start();
    if (!wait) {
      try {
        proc.stdin.write(JSON.stringify(payload) + '\n');
      } catch {}
      return Promise.resolve({ ok: true });
    }
    const id = String(++counter);
    return new Promise((resolve) => {
      const timer = setTimeout(() => {
        if (pending.has(id)) {
          pending.delete(id);
          resolve({ ok: false, error: 'timeout' });
        }
      }, timeoutMs);
      pending.set(id, {
        resolve: (res) => {
          clearTimeout(timer);
          resolve(res);
        }
      });
      try {
        proc.stdin.write(JSON.stringify({ ...payload, id }) + '\n');
      } catch {
        clearTimeout(timer);
        pending.delete(id);
        resolve({ ok: false, error: 'write_failed' });
      }
    });
  }

  if (!lazy) start();
  return { send };
}

// ---- High-Speed Binary JPEG Stream Worker (helper.exe --stream) ----
function createBinaryStreamWorker() {
  let proc = null;
  let binBuf = Buffer.alloc(0);
  const queue = [];

  function start() {
    if (proc) return;
    proc = spawn(HELPER_PATH, ['--stream'], { stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true });
    proc.stdout.on('data', (chunk) => {
      binBuf = binBuf.length === 0 ? chunk : Buffer.concat([binBuf, chunk]);
      while (binBuf.length >= 4) {
        const frameLen = binBuf.readInt32LE(0);
        if (frameLen <= 0) {
          binBuf = binBuf.subarray(4);
          const next = queue.shift();
          if (next) {
            clearTimeout(next.timer);
            next.resolve(null);
          }
          continue;
        }
        if (binBuf.length < 4 + frameLen) break;
        const jpeg = Buffer.from(binBuf.subarray(4, 4 + frameLen));
        binBuf = binBuf.subarray(4 + frameLen);
        const next = queue.shift();
        if (next) {
          clearTimeout(next.timer);
          next.resolve(jpeg);
        }
      }
    });
    proc.on('exit', () => {
      proc = null;
      binBuf = Buffer.alloc(0);
      while (queue.length) {
        const item = queue.shift();
        clearTimeout(item.timer);
        item.resolve(null);
      }
      setTimeout(start, 400);
    });
  }

  function capture(monitor, maxWidth, quality) {
    if (!proc) start();
    return new Promise((resolve) => {
      const entry = { resolve, timer: null };
      entry.timer = setTimeout(() => {
        const idx = queue.indexOf(entry);
        if (idx !== -1) queue.splice(idx, 1);
        resolve(null);
      }, 2500);
      queue.push(entry);
      try {
        proc.stdin.write(`${monitor} ${maxWidth} ${quality}\n`);
      } catch {
        clearTimeout(entry.timer);
        const idx = queue.indexOf(entry);
        if (idx !== -1) queue.splice(idx, 1);
        resolve(null);
      }
    });
  }

  start();
  return { capture };
}

const inputWorker = createJsonHelperWorker(3000, false);
const telemetryWorker = createJsonHelperWorker(4500, true);
const streamWorker = createBinaryStreamWorker();
const sendHelper = inputWorker.send;

// ---- Per-Core & Total CPU Sampler via Node os.cpus() ----
let prevCpus = os.cpus();

function sampleNodeCpu() {
  const cur = os.cpus();
  if (!cur || !cur.length) {
    return { model: 'CPU', ghz: '0.0', logicalCores: 1, pct: 0, cores: [0], uptimeSec: Math.floor(os.uptime()) };
  }
  const corePcts = [];
  let sumBusy = 0;
  let sumTotal = 0;

  for (let i = 0; i < cur.length; i++) {
    const c = cur[i].times;
    const p = prevCpus[i] ? prevCpus[i].times : c;
    const dUser = Math.max(0, c.user - p.user);
    const dNice = Math.max(0, c.nice - p.nice);
    const dSys = Math.max(0, c.sys - p.sys);
    const dIrq = Math.max(0, c.irq - p.irq);
    const dIdle = Math.max(0, c.idle - p.idle);
    const busy = dUser + dNice + dSys + dIrq;
    const tot = busy + dIdle;
    sumBusy += busy;
    sumTotal += tot;
    corePcts.push(tot > 0 ? Math.min(100, Math.round((busy * 100) / tot)) : 0);
  }
  prevCpus = cur;

  const totalPct = sumTotal > 0 ? Math.min(100, Math.round((sumBusy * 100) / sumTotal)) : 0;
  const modelClean = String(cur[0].model || 'CPU').replace(/\s+/g, ' ').trim();
  const ghz = ((cur[0].speed || 0) / 1000).toFixed(2);

  return {
    model: modelClean,
    ghz,
    logicalCores: cur.length,
    pct: totalPct,
    cores: corePcts,
    uptimeSec: Math.floor(os.uptime())
  };
}

let inflightTelemetry = null;
let lastTelemetryTime = 0;
let lastTelemetryData = null;

async function getUnifiedTelemetry() {
  const now = Date.now();
  if (inflightTelemetry) return inflightTelemetry;
  if (lastTelemetryData && now - lastTelemetryTime < 420) return lastTelemetryData;

  inflightTelemetry = (async () => {
    const cpu = sampleNodeCpu();
    const hw = await telemetryWorker.send({ cmd: 'get_telemetry' }, true);
    const payload = {
      type: 'telemetry',
      ok: true,
      cpu,
      gpu: hw.gpu || null,
      ram: hw.ram || null,
      disk: hw.disk || null,
      net: hw.net || null,
      processCount: hw.processCount || 0,
      processes: Array.isArray(hw.processes) ? hw.processes : []
    };
    lastTelemetryData = payload;
    lastTelemetryTime = Date.now();
    return payload;
  })().finally(() => {
    inflightTelemetry = null;
  });

  return inflightTelemetry;
}

function captureRawJpeg(monitor, maxWidth, quality) {
  return streamWorker.capture(monitor, maxWidth, quality);
}

// ---- RFC 6455 WebSocket Helpers ----
const clients = new Set();

function writeWsFrame(socket, opcodeByte, payloadBuf) {
  if (socket.destroyed || !socket.writable) return;
  const len = payloadBuf.length;
  let header;
  if (len < 126) {
    header = Buffer.from([opcodeByte, len]);
  } else if (len < 65536) {
    header = Buffer.alloc(4);
    header[0] = opcodeByte;
    header[1] = 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.alloc(10);
    header[0] = opcodeByte;
    header[1] = 127;
    header.writeBigUInt64BE(BigInt(len), 2);
  }
  try {
    socket.write(Buffer.concat([header, payloadBuf]));
  } catch {}
}

function wsSend(socket, obj) {
  writeWsFrame(socket, 0x81, Buffer.from(JSON.stringify(obj), 'utf8'));
}

function wsSendBinary(socket, buf) {
  writeWsFrame(socket, 0x82, buf);
}

function upgradeWs(req, socket) {
  const key = req.headers['sec-websocket-key'];
  if (!key) {
    socket.destroy();
    return false;
  }
  socket.setNoDelay(true);
  const accept = crypto
    .createHash('sha1')
    .update(key + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11')
    .digest('base64');

  socket.write(
    'HTTP/1.1 101 Switching Protocols\r\n' +
    'Upgrade: websocket\r\n' +
    'Connection: Upgrade\r\n' +
    `Sec-WebSocket-Accept: ${accept}\r\n\r\n`
  );
  return true;
}

function attachWsReader(socket, onTextMessage) {
  let buffer = Buffer.alloc(0);
  socket.on('data', (chunk) => {
    buffer = buffer.length === 0 ? chunk : Buffer.concat([buffer, chunk]);
    while (buffer.length >= 2) {
      const b0 = buffer[0];
      const b1 = buffer[1];
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      let payloadLen = b1 & 0x7f;
      let offset = 2;

      if (payloadLen === 126) {
        if (buffer.length < 4) return;
        payloadLen = buffer.readUInt16BE(2);
        offset = 4;
      } else if (payloadLen === 127) {
        if (buffer.length < 10) return;
        payloadLen = Number(buffer.readBigUInt64BE(2));
        offset = 10;
      }

      const maskLen = masked ? 4 : 0;
      if (buffer.length < offset + maskLen + payloadLen) return;

      const maskKey = masked ? buffer.subarray(offset, offset + 4) : null;
      offset += maskLen;
      const payload = Buffer.from(buffer.subarray(offset, offset + payloadLen));
      buffer = buffer.subarray(offset + payloadLen);

      if (masked && maskKey) {
        for (let i = 0; i < payload.length; i++) {
          payload[i] ^= maskKey[i % 4];
        }
      }

      if (opcode === 0x8) {
        socket.end();
        return;
      }
      if (opcode === 0x9) {
        const pong = Buffer.concat([Buffer.from([0x8a, payload.length & 0x7f]), payload.subarray(0, 125)]);
        try { socket.write(pong); } catch {}
        continue;
      }
      if (opcode === 0x1) {
        onTextMessage(payload.toString('utf8'));
      }
    }
  });
}

function broadcast(obj) {
  for (const c of clients) {
    if (c.authed) wsSend(c.socket, obj);
  }
}

// ---- Control WebSocket (/ws) ----
function handleWsConnection(req, socket) {
  if (!upgradeWs(req, socket)) return;

  const client = { socket, authed: false };
  clients.add(client);

  if (!config.pin) {
    wsSend(socket, { type: 'pin_setup_required' });
  } else {
    wsSend(socket, { type: 'auth_required' });
  }

  attachWsReader(socket, (text) => handleWsMessage(client, text));
  socket.on('close', () => clients.delete(client));
  socket.on('error', () => clients.delete(client));
}

// ---- Dedicated High-FPS Pipelined Screen WebSocket (/ws-screen) ----
function handleScreenWsConnection(req, socket, parsedUrl) {
  const token = parsedUrl.searchParams.get('token') || '';
  if (token !== STREAM_TOKEN) {
    socket.write('HTTP/1.1 401 Unauthorized\r\n\r\n');
    socket.destroy();
    return;
  }
  if (!upgradeWs(req, socket)) return;

  let closed = false;
  let monitor = parseInt(parsedUrl.searchParams.get('m') ?? '0', 10) || 0;
  let maxWidth = parseInt(parsedUrl.searchParams.get('w') ?? '960', 10) || 960;
  let quality = parseInt(parsedUrl.searchParams.get('q') ?? '44', 10) || 44;
  let inFlight = 0;
  const MAX_IN_FLIGHT = 2;
  let nextSeq = 0;
  let lastSentSeq = -1;

  function launchCapture() {
    if (closed || !socket.writable || inFlight >= MAX_IN_FLIGHT) return;
    inFlight++;
    const seq = nextSeq++;
    captureRawJpeg(monitor, maxWidth, quality).then((jpeg) => {
      if (closed || !socket.writable) return;
      // Drop out-of-order older frame so video never stutters backward
      if (jpeg && jpeg.length > 0 && seq > lastSentSeq) {
        lastSentSeq = seq;
        wsSendBinary(socket, jpeg);
      } else {
        inFlight = Math.max(0, inFlight - 1);
        setTimeout(launchCapture, 16);
      }
    });
  }

  function pump() {
    if (closed) return;
    if (inFlight === 0) {
      launchCapture();
      setTimeout(launchCapture, 18); // Half-frame phase offset across 2 workers!
    } else if (inFlight < MAX_IN_FLIGHT) {
      launchCapture();
    }
  }

  attachWsReader(socket, (raw) => {
    if (raw === '1') {
      inFlight = Math.max(0, inFlight - 1);
      launchCapture();
      return;
    }
    try {
      const cfg = JSON.parse(raw);
      if (typeof cfg.m === 'number') monitor = cfg.m;
      if (typeof cfg.w === 'number') maxWidth = cfg.w;
      if (typeof cfg.q === 'number') quality = cfg.q;
      pump();
    } catch {}
  });

  socket.on('close', () => { closed = true; });
  socket.on('error', () => { closed = true; });

  pump();
}

async function handleWsMessage(client, raw) {
  let msg;
  try {
    msg = JSON.parse(raw);
  } catch {
    return;
  }

  if (msg.cmd === 'set_pin') {
    if (config.pin) {
      wsSend(client.socket, { type: 'auth_error', message: 'PIN zaten ayarlı' });
      return;
    }
    const newPin = String(msg.pin || '').trim();
    if (!/^\d{4}$/.test(newPin)) {
      wsSend(client.socket, { type: 'auth_error', message: 'PIN 4 rakam olmalı' });
      return;
    }
    config.pin = newPin;
    try {
      fs.writeFileSync(CONFIG_PATH, JSON.stringify(config, null, 2), 'utf8');
    } catch {}
    client.authed = true;
    wsSend(client.socket, { type: 'auth_ok', streamToken: STREAM_TOKEN });
    const st = await sendHelper({ cmd: 'get_state' });
    wsSend(client.socket, { type: 'state', ...st });
    return;
  }

  if (msg.cmd === 'auth') {
    if (config.pin && String(msg.pin) === String(config.pin)) {
      client.authed = true;
      wsSend(client.socket, { type: 'auth_ok', streamToken: STREAM_TOKEN });
      const st = await sendHelper({ cmd: 'get_state' });
      wsSend(client.socket, { type: 'state', ...st });
    } else {
      wsSend(client.socket, { type: 'auth_error', message: 'Hatalı PIN' });
    }
    return;
  }

  if (!client.authed) {
    wsSend(client.socket, { type: config.pin ? 'auth_required' : 'pin_setup_required' });
    return;
  }

  const fastCmds = new Set([
    'mouse_move',
    'mouse_scroll',
    'mouse_click',
    'mouse_down',
    'mouse_up',
    'mouse_abs',
    'type_text',
    'paste_text',
    'osk_key',
    'key',
    'open_url',
    'sleep',
    'lock'
  ]);
  if (fastCmds.has(msg.cmd)) {
    sendHelper(msg, false);
    return;
  }

  if (msg.cmd === 'get_telemetry') {
    const tel = await getUnifiedTelemetry();
    wsSend(client.socket, tel);
    return;
  }

  if (msg.cmd === 'kill_process') {
    const targetPid = Number(msg.pid) || 0;
    const kr = await telemetryWorker.send({ cmd: 'kill_process', pid: targetPid, serverPid: process.pid }, true);
    wsSend(client.socket, { type: 'kill_result', ok: !!kr.ok, pid: targetPid, error: kr.error || '' });
    lastTelemetryTime = 0;
    const tel = await getUnifiedTelemetry();
    broadcast(tel);
    return;
  }

  const res = await sendHelper(msg, true);
  if (msg.cmd === 'get_state') {
    wsSend(client.socket, { type: 'state', ...res });
  } else if (
    msg.cmd === 'set_volume' ||
    msg.cmd === 'toggle_mute' ||
    msg.cmd === 'toggle_mic' ||
    msg.cmd === 'set_brightness' ||
    msg.cmd === 'set_app_volume' ||
    msg.cmd === 'set_app_mute' ||
    msg.cmd === 'set_audio_device'
  ) {
    const st = await sendHelper({ cmd: 'get_state' }, true);
    broadcast({ type: 'state', ...st });
  }
}

// ---- HTTP Static Server ----
const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.js': 'application/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8'
};

function getLocalIps() {
  const ips = [];
  const nets = os.networkInterfaces();
  for (const name of Object.keys(nets)) {
    for (const net of nets[name]) {
      if (net.family === 'IPv4' && !net.internal) {
        ips.push({ name, address: net.address });
      }
    }
  }
  return ips;
}

const server = http.createServer(async (req, res) => {
  const parsed = new URL(req.url || '/', 'http://localhost');
  const urlPath = parsed.pathname;

  if (urlPath === '/api/info') {
    res.writeHead(200, { 'Content-Type': 'application/json; charset=utf-8' });
    res.end(JSON.stringify({ ok: true, hostname: os.hostname(), ips: getLocalIps(), port: config.port }));
    return;
  }

  if (urlPath === '/api/frame') {
    const token = parsed.searchParams.get('token') || '';
    if (token !== STREAM_TOKEN) {
      res.writeHead(401);
      res.end('Unauthorized');
      return;
    }
    const monitor = parseInt(parsed.searchParams.get('m') ?? '0', 10);
    const maxWidth = parseInt(parsed.searchParams.get('w') ?? '1088', 10);
    const quality = parseInt(parsed.searchParams.get('q') ?? '48', 10);
    const buf = await captureRawJpeg(
      Number.isNaN(monitor) ? 0 : monitor,
      Number.isNaN(maxWidth) ? 1088 : maxWidth,
      Number.isNaN(quality) ? 48 : quality
    );
    if (!buf) {
      res.writeHead(503);
      res.end('Capture unavailable');
      return;
    }
    res.writeHead(200, {
      'Content-Type': 'image/jpeg',
      'Content-Length': buf.length,
      'Cache-Control': 'no-store, no-cache, must-revalidate'
    });
    res.end(buf);
    return;
  }

  let filePath = path.join(PUBLIC_DIR, urlPath === '/' ? 'index.html' : urlPath);
  if (!filePath.startsWith(PUBLIC_DIR)) {
    res.writeHead(403);
    res.end('Forbidden');
    return;
  }

  fs.readFile(filePath, (err, data) => {
    if (err) {
      res.writeHead(404);
      res.end('Not found');
      return;
    }
    const ext = path.extname(filePath);
    res.writeHead(200, {
      'Content-Type': MIME[ext] || 'application/octet-stream',
      'Cache-Control': 'no-cache'
    });
    res.end(data);
  });
});

server.on('upgrade', (req, socket) => {
  const parsed = new URL(req.url || '/', 'http://localhost');
  if (parsed.pathname === '/ws') {
    handleWsConnection(req, socket);
  } else if (parsed.pathname === '/ws-screen') {
    handleScreenWsConnection(req, socket, parsed);
  } else {
    socket.destroy();
  }
});

const PID_PATH = path.join(ROOT, 'phoneui.pid');
try { fs.writeFileSync(PID_PATH, String(process.pid)); } catch {}

server.listen(config.port, '0.0.0.0', () => {
  console.log(`PhoneUi listening on http://0.0.0.0:${config.port}`);
  for (const ip of getLocalIps()) {
    console.log(`  -> http://${ip.address}:${config.port} (${ip.name})`);
  }
});
