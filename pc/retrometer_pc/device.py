# RetroMeter. Creator: Sina Jahanbakhsh
"""USB serial link to the RetroMeter (ESP32-C3 native USB)."""
import time

import serial
import serial.tools.list_ports

ESPRESSIF_VID = 0x303A


def find_port():
    for p in serial.tools.list_ports.comports():
        if p.vid == ESPRESSIF_VID:
            return p.device
    return None


def encode(frame):
    m = frame.meters
    lcd = "".join(f"L{2 * p + 1} {l1}\nL{2 * p + 2} {l2}\n" for p, (l1, l2) in enumerate(frame.pages))
    return (f"M {m[0]} {m[1]} {m[2]}\n"
            + lcd +
            f"F {frame.filament}\n"
            f"D {frame.disk}\n").encode("latin-1", "replace")


class RetroMeterDevice:
    @property
    def connected(self):
        return self.ser is not None

    def connect(self):
        port = self.port or find_port()
        if not port:
            raise OSError("RetroMeter not found on USB")
        s = serial.Serial(port, 115200, timeout=0.5, write_timeout=1)
        time.sleep(0.3)
        s.reset_input_buffer()
        s.write(b"?\n")
        t0 = time.time()
        while time.time() - t0 < 6:           # opening the port restarts the board; it answers after ~3 s
            line = s.readline().decode("latin-1", "replace").strip()
            if line.startswith("RETROMETER"):
                self.firmware = line
                break
        self.ser = s
        return port

    def __init__(self, port=None):
        self.port = port
        self.ser = None
        self.firmware = None
        self.page = None           # LCD page the board reports ("PAGE n"), None until it changes

    def send(self, frame):
        self.ser.write(encode(frame))
        if self.ser.in_waiting:
            for line in self.ser.read(self.ser.in_waiting).decode("latin-1", "replace").splitlines():
                if line.startswith("PAGE "):
                    try:
                        self.page = int(line[5:])
                    except ValueError:
                        pass

    def command(self, text):
        self.ser.write((text.strip() + "\n").encode("latin-1", "replace"))

    def close(self):
        try:
            if self.ser:
                self.ser.close()
        finally:
            self.ser = None
