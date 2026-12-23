# RetroMeter. Creator: Sina Jahanbakhsh
"""Command line runner: python retrometer.py [--port COM5] [--dry-run] [--list]"""
import argparse
import time

from . import config as cfg
from .display import FrameBuilder, PAGE_ORDER, DOWN, UP, DEG
from .sensors import SensorHub


def show(s):
    return s.replace(DOWN, "↓").replace(UP, "↑").replace(DEG, "°")


def main(argv=None):
    ap = argparse.ArgumentParser(description="Send PC stats to the RetroMeter")
    ap.add_argument("--port", help="serial port, e.g. COM5 or /dev/ttyACM0 (default: auto)")
    ap.add_argument("--dry-run", action="store_true", help="no board: print what would be sent")
    ap.add_argument("--list", action="store_true", help="show detected hardware and every metric")
    a = ap.parse_args(argv)

    hub = SensorHub(cfg.LHM_URL)
    builder = FrameBuilder(cfg)

    if a.list:
        time.sleep(1)
        m = hub.read()
        for line in hub.describe():
            print(line)
        for k, v in sorted(m.items()):
            print(f"  {k:14s} {v:10.1f}")
        f = builder.build(m)
        for name, (l1, l2) in zip(PAGE_ORDER, f.pages):
            print(f"LCD {name:6s} |" + show(l1) + "|")
            print("           |" + show(l2) + "|")
        return

    for line in hub.describe():
        print(line)

    dev = None
    if not a.dry_run:
        from .device import RetroMeterDevice
        dev = RetroMeterDevice(a.port)

    while True:
        try:
            if dev and not dev.connected:
                port = dev.connect()
                print("connected on", port, dev.firmware or "(no reply to ?)")
                dev.command(f"X {cfg.FILAMENT_CAP_PERCENT}")   # filament brightness cap
            f = builder.build(hub.read())
            if dev:
                dev.send(f)
            else:
                lcd = "  ".join(f"|{show(a)}|{show(b)}|" for a, b in f.pages)
                print(f"meters {f.meters}  fil {f.filament:3d}  disk {f.disk:4d}  {lcd}")
            time.sleep(1 / cfg.UPDATE_HZ)
        except KeyboardInterrupt:
            break
        except OSError as e:
            if not dev:
                raise
            print("waiting for RetroMeter:", e)
            dev.close()
            time.sleep(3)
