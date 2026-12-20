import json
import os
from threading import Event, Thread

prefix = "\\\\.\\pipe\\"
name = os.environ["SR_PLUGIN_PIPE"]
stop = Event()


def send(kind, **fields):
    tx.write((json.dumps({"type": kind, **fields}) + "\n").encode("utf-8"))


def heartbeat():
    while not stop.wait(4):
        send("heartbeat")


with open(prefix + name, "r+b", buffering=0) as tx:
    send("hello", api=1, token=os.environ["SR_PLUGIN_TOKEN"], verb="split")
    ack = json.loads(tx.readline())
    if ack["type"] != "split" or ack["map"] != name + ".rx":
        raise RuntimeError("Expected split-pipe acknowledgement")

    with open(prefix + ack["map"], "rb") as rx:
        config = json.loads(rx.readline())
        if config["type"] != "configure":
            raise RuntimeError("Expected configure")
        send("register", nodes=[])
        send("osd.show", id="ready", text="Python ready")
        timer = Thread(target=heartbeat)
        timer.start()
        try:
            for line in rx:
                if json.loads(line)["type"] == "shutdown":
                    break
        finally:
            stop.set()
            timer.join()
