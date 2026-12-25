import json
import os
from threading import Event, Lock, Thread

prefix = "\\\\.\\pipe\\"
name = os.environ["SR_PLUGIN_PIPE"]
stop = Event()
tx_lock = Lock()


def send(tx, kind, **fields):
    payload = (json.dumps({"type": kind, **fields}) + "\n").encode("utf-8")
    with tx_lock:
        if stop.is_set():
            return
        tx.write(payload)


def heartbeat(tx):
    while not stop.wait(4):
        try:
            send(tx, "heartbeat")
        except OSError:
            stop.set()
            break


with open(prefix + name, "r+b", buffering=0) as tx:
    send(tx, "hello", api=1, token=os.environ["SR_PLUGIN_TOKEN"], verb="split")
    ack = json.loads(tx.readline())
    if ack.get("type") != "split" or ack.get("map") != name + ".rx":
        raise RuntimeError("Expected split-pipe acknowledgement")

    with open(prefix + ack["map"], "rb") as rx:
        registered = False
        timer = Thread(target=heartbeat, args=(tx,), daemon=True)
        try:
            for raw in rx:
                line = raw.strip()
                if not line:
                    continue
                message = json.loads(line)
                msg_type = message.get("type")
                if msg_type == "shutdown":
                    break
                if msg_type == "configure" and not registered:
                    registered = True
                    send(tx, "register", nodes=[])
                    send(tx, "osd.show", id="ready", text="Python ready")
                    timer.start()
        except OSError:
            pass
        finally:
            stop.set()
            if timer.is_alive():
                timer.join(timeout=1)
