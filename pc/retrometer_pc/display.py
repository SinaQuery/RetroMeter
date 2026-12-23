# RetroMeter. Creator: Sina Jahanbakhsh
"""Turns metrics into a Frame: what the meters, LCD and LEDs should show."""
from dataclasses import dataclass

DOWN, UP = "\x01", "\x02"          # custom LCD characters defined in the firmware
DEG = "\xdf"                       # HD44780 degree sign


# Firmware page numbers: L1/L2 = page 0, L3/L4 = page 1, L5/L6 = page 2
PAGE_ORDER = ("center", "left", "right")


@dataclass
class Frame:
    meters: tuple                  # 3 values, permille 0..1000
    pages: tuple                   # 3 x (line1, line2), in PAGE_ORDER
    filament: int                  # 0..255
    disk: int                      # 0..1000

    @property
    def line1(self):               # centre page, kept for older callers
        return self.pages[0][0]

    @property
    def line2(self):
        return self.pages[0][1]


class _Missing(float):
    def __format__(self, spec):
        w = "".join(ch for ch in spec.split(".")[0] if ch.isdigit())
        return "--".rjust(int(w) if w else 2)


class _Vals(dict):
    def __missing__(self, k):
        return _Missing(0)


def rate(mbps):
    """Bit rate in exactly 6 chars: ' 850Kb', '12.3Mb', ' 123Mb', '1.23Gb'."""
    if mbps is None:
        return "    --"
    if mbps < 1:
        return f"{mbps * 1000:4.0f}Kb"
    if mbps < 100:
        return f"{mbps:4.1f}Mb"
    if mbps < 1000:
        return f"{mbps:4.0f}Mb"
    return f"{mbps / 1000:4.2f}Gb"


def size(nbytes):
    """Data amount in exactly 6 chars: ' 850MB', '12.3GB', ' 123GB', '1.23TB'."""
    if nbytes is None:
        return "    --"
    mb = nbytes / 1e6
    if mb < 1000:
        return f"{mb:4.0f}MB"
    gb = mb / 1000
    if gb < 100:
        return f"{gb:4.1f}GB"
    if gb < 1000:
        return f"{gb:4.0f}GB"
    return f"{gb / 1000:4.2f}TB"


def fmt_line(template, m):
    v = _Vals(m)
    v.update(down=DOWN, up=UP, net_down_s=rate(m.get("net_down")), net_up_s=rate(m.get("net_up")),
             net_rx_total_s=size(m.get("net_rx_total")), net_tx_total_s=size(m.get("net_tx_total")))
    for k in ("cpu", "gpu"):
        if m.get(k + "_clock") is not None:
            v[k + "_ghz"] = m[k + "_clock"] / 1000
    return template.format_map(v).replace("°", DEG)[:16].ljust(16)


class FrameBuilder:
    def __init__(self, cfg):
        self.cfg = cfg

    def permille(self, name, m):
        v = m.get(name)
        if v is None:
            return 0
        lo, hi = self.cfg.RANGES.get(name, (0, 100))
        return int(max(0, min(1000, (v - lo) * 1000 / (hi - lo))))

    def build(self, m):
        c = self.cfg
        pages = tuple((fmt_line(c.LCD_SWITCH_PAGES[p][0], m), fmt_line(c.LCD_SWITCH_PAGES[p][1], m))
                      for p in PAGE_ORDER)
        if c.FILAMENT_MODE == "load":
            load = max(m.get("cpu", 0), m.get("gpu", 0)) / 100
            fil = int(c.FILAMENT_MIN + (c.FILAMENT_MAX - c.FILAMENT_MIN) * load)
        else:
            fil = c.FILAMENT_MAX
        d = max(m.get("disk_busy", 0) / c.DISK_LED_FULL_BUSY, m.get("disk", 0) / c.DISK_LED_FULL_MBS)
        disk = 0 if m.get("disk", 0) < 0.01 else int(max(50, min(1000, d * 1000)))
        return Frame(tuple(self.permille(n, m) for n in c.METERS), pages, fil, disk)
