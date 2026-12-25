import { connect } from 'node:net';
import { createInterface } from 'node:readline';

const pipe = connect('\\\\.\\pipe\\' + process.env.SR_PLUGIN_PIPE);
const send = frame => {
  if (!pipe.destroyed && pipe.writable) pipe.write(JSON.stringify(frame) + '\n');
};
let tick;
let registered = false;
let reqId = 0;

function renderView(gain, bypass) {
  send({
    type: 'ui.set_view',
    id: 'dsp',
    ui: {
      slot: 'main.sidebar',
      title: 'Hybrid Gain',
      titles: { 'zh-CN': '混合增益示例' },
      state: { gain, bypass },
      root: {
        type: 'column',
        padding: 16,
        gap: 12,
        children: [
          { type: 'text', text: 'Hybrid DSP Control · 混合 DSP 控制', height: 28, style: { fontSize: 18, fontWeight: 600 } },
          { type: 'slider', id: 'gain', min: 0, max: 100, $bind: 'gain', height: 32 },
          { type: 'toggle', id: 'bypass', text: 'Bypass · 旁路', $bind: 'bypass', height: 32 }
        ]
      }
    }
  });
}

pipe.on('connect', () => send({ type: 'hello', api: 1, token: process.env.SR_PLUGIN_TOKEN }));
pipe.on('close', () => clearInterval(tick));
pipe.on('error', error => {
  if (error.code !== 'EPIPE' && error.code !== 'ECONNRESET') console.error(error.message);
});

try {
  for await (const line of createInterface({ input: pipe })) {
    if (!line.trim()) continue;
    const msg = JSON.parse(line);
    if (msg.type === 'shutdown') break;
    if (msg.type === 'configure' && !registered) {
      registered = true;
      // The host manages the paired audio_dsp node; register only process nodes here.
      send({ type: 'register', nodes: [] });
      renderView(50, false);
      send({ type: 'dsp.get', id: 'init' });
      tick = setInterval(() => send({ type: 'heartbeat' }), 4000);
    } else if (msg.type === 'reply' && msg.id === 'init' && msg.ok && msg.payload?.state) {
      const p = msg.payload.state.parameters ?? {};
      const gain = Number(p.gain ?? 50);
      const bypass = p.bypass === 'true';
      send({ type: 'ui.patch_state', id: 'dsp', ui: { gain, bypass } });
    } else if (msg.type === 'ui.event' && msg.id === 'dsp' && msg.verb === 'change') {
      const id = 'set' + (++reqId);
      if (msg.node === 'gain') {
        send({ type: 'dsp.set', id, parameters: { gain: String(msg.value) } });
      } else if (msg.node === 'bypass') {
        send({ type: 'dsp.set', id, parameters: { bypass: msg.value === 'true' ? 'true' : 'false' } });
      }
    }
  }
} finally {
  clearInterval(tick);
  pipe.destroy();
}
