# RetroMeter. Creator: Sina Jahanbakhsh
"""Collects every metric into one flat dict. No serial, no formatting."""
import os
import sys
import time

import psutil

from . import gpu as gpu_mod
from .lhm import LhmClient


class SensorHub:
    def __init__(self, lhm_url="http://localhost:8085/data.json"):
        psutil.cpu_percent(interval=None)
        self._net = psutil.net_io_counters()
        self._disk = psutil.disk_io_counters()
        self._t = time.time()
        self._rapl, self._rapl_last = None, None
        self.lhm = LhmClient(lhm_url) if sys.platform == "win32" else None
        self.gpu = gpu_mod.detect(self.lhm)

    def _rapl_watts(self, now):
        """CPU package power on Linux from the RAPL energy counter (Intel, and AMD Zen on 5.8+ kernels).
        The file is root-only on most distros: see pc/README.md for the one-line permission fix."""
        if self._rapl is False:
            return None
        try:
            if self._rapl is None:
                self._rapl = next(p for p in ("/sys/class/powercap/intel-rapl:0", "/sys/class/powercap/amd-rapl:0")
                                  if os.path.exists(p + "/energy_uj"))
                self._rapl_max = int(open(self._rapl + "/max_energy_range_uj").read())
            e = int(open(self._rapl + "/energy_uj").read())
        except (StopIteration, OSError, ValueError):
            self._rapl = False
            return None
        last, self._rapl_last = self._rapl_last, (now, e)
        if last is None or now <= last[0]:
            return None
        de = e - last[1]
        if de < 0:
            de += self._rapl_max                             # counter wrapped
        return de / 1e6 / (now - last[0])

    def describe(self):
        lines = [f"GPU: {self.gpu.name} [{self.gpu.vendor}] via {self.gpu.source}"]
        if self.lhm is not None:
            lines.append("LibreHardwareMonitor: " + ("connected" if self.lhm.ok else "not reachable (CPU/NVMe temps need it)"))
        return lines

    def read(self):
        m = {}
        now = time.time()
        dt = max(now - self._t, 1e-3)
        self._t = now

        m["cpu"] = psutil.cpu_percent(interval=None)
        vm = psutil.virtual_memory()
        m["ram"] = vm.percent
        m["ram_used_gb"] = vm.used / 2**30

        net = psutil.net_io_counters()
        m["net_down"] = max(0.0, (net.bytes_recv - self._net.bytes_recv) * 8 / dt / 1e6)
        m["net_up"] = max(0.0, (net.bytes_sent - self._net.bytes_sent) * 8 / dt / 1e6)
        m["net_rx_total"] = float(net.bytes_recv)          # bytes since boot, all adapters
        m["net_tx_total"] = float(net.bytes_sent)
        self._net = net

        disk = psutil.disk_io_counters()
        if disk and self._disk:
            m["disk"] = max(0.0, ((disk.read_bytes - self._disk.read_bytes)
                                  + (disk.write_bytes - self._disk.write_bytes)) / dt / 1e6)
            if hasattr(disk, "busy_time"):
                busy = disk.busy_time - self._disk.busy_time
            else:
                busy = (disk.read_time - self._disk.read_time) + (disk.write_time - self._disk.write_time)
            m["disk_busy"] = max(0.0, min(100.0, busy / (dt * 1000) * 100))
        self._disk = disk

        m.update(self.gpu.read())

        if sys.platform.startswith("linux"):
            try:                                             # live average clock (Windows: LHM)
                f = psutil.cpu_freq()
                if f and f.current:
                    m["cpu_clock"] = float(f.current)
            except Exception:
                pass
            m["cpu_power"] = self._rapl_watts(now)

        if hasattr(psutil, "sensors_temperatures"):          # Linux / BSD
            try:
                t = psutil.sensors_temperatures()
                for key in ("coretemp", "k10temp", "zenpower", "cpu_thermal"):
                    if t.get(key):
                        pkg = [s.current for s in t[key] if s.label.lower().startswith(("package", "tctl", "tdie"))]
                        m["cpu_temp"] = pkg[0] if pkg else max(s.current for s in t[key])
                        break
                if t.get("nvme"):
                    comp = [s.current for s in t["nvme"] if s.label.lower() == "composite"]
                    m["nvme_temp"] = comp[0] if comp else t["nvme"][0].current
            except Exception:
                pass

        if self.lhm is not None:                             # Windows
            for k, v in self.lhm.read(self.gpu.vendor if self.gpu.vendor != "none" else None).items():
                m.setdefault(k, v)
        return {k: v for k, v in m.items() if v is not None}
