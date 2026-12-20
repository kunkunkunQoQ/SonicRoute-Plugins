import { connect } from 'node:net';
import { createInterface } from 'node:readline';

const pipe = connect('\\\\.\\pipe\\' + process.env.SR_PLUGIN_PIPE);
const send = frame => pipe.write(JSON.stringify(frame) + '\n');
let tick;

pipe.on('connect', () => send({ type: 'hello', api: 1, token: process.env.SR_PLUGIN_TOKEN }));
pipe.on('close', () => clearInterval(tick));
pipe.on('error', error => console.error(error.message));

for await (const line of createInterface({ input: pipe })) {
  const message = JSON.parse(line);
  if (message.type === 'shutdown') break;
  if (message.type === 'configure' && !tick) {
    send({ type: 'register', nodes: [] });
    send({ type: 'osd.show', id: 'ready', text: 'Node.js ready' });
    tick = setInterval(() => send({ type: 'heartbeat' }), 4000);
  }
}
pipe.destroy();
