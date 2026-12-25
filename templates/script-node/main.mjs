import { connect } from 'node:net';
import { createInterface } from 'node:readline';

const pipe = connect('\\\\.\\pipe\\' + process.env.SR_PLUGIN_PIPE);
const send = frame => {
  if (!pipe.destroyed && pipe.writable) pipe.write(JSON.stringify(frame) + '\n');
};
let tick;
let registered = false;

pipe.on('connect', () => send({ type: 'hello', api: 1, token: process.env.SR_PLUGIN_TOKEN }));
pipe.on('close', () => clearInterval(tick));
pipe.on('error', error => {
  if (error.code !== 'EPIPE' && error.code !== 'ECONNRESET') console.error(error.message);
});

try {
  for await (const line of createInterface({ input: pipe })) {
    if (!line.trim()) continue;
    const message = JSON.parse(line);
    if (message.type === 'shutdown') break;
    if (message.type === 'configure' && !registered) {
      registered = true;
      send({ type: 'register', nodes: [] });
      send({ type: 'osd.show', id: 'ready', text: 'Node.js ready' });
      tick = setInterval(() => send({ type: 'heartbeat' }), 4000);
    }
  }
} finally {
  clearInterval(tick);
  pipe.destroy();
}
