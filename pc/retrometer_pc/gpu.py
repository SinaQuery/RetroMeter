# RetroMeter. Creator: Sina Jahanbakhsh
"""GPU auto-detection and readers.

detect() picks the best backend for the discrete GPU in this PC:
  NVIDIA (Windows/Linux) -> NVML (nvidia-ml-py), falls back to LibreHardwareMonitor on Windows
  AMD on Linux           -> amdgpu sysfs (no extra software)
  AMD on Windows         -> LibreHardwareMonitor (AMD has no simple Python API there)
  Intel / none           -> LibreHardwareMonitor on Windows if present, else no GPU data
"""
import glob
import os
import subprocess
import sys

VENDOR_IDS = {"0x10de": "nvidia", "0x1002": "amd", "0x8086": "intel"}


def list_gpus():
    """Names/vendors of the display adapters, without any extra library."""
    found = []
    if sys.platform == "win32":
        try:
            out = subprocess.run(
                ["powershell", "-NoProfile", "-Command",
                 "Get-CimInstance Win32_VideoController | ForEach-Object { $_.Name }"],
                capture_output=True, text=True, timeout=8,
                creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)).stdout
            for name in filter(None, (l.strip() for l in out.splitlines())):
                n = name.lower()
                v = "nvidia" if "nvidia" in n else "amd" if ("amd" in n or "radeon" in n) else "intel" if "intel" in n else "other"
                found.append((v, name))
        except Exception:
            pass
    elif sys.platform.startswith("linux"):
        for dev in sorted(glob.glob("/sys/class/drm/card[0-9]*/device")):
            try:
                vid = open(os.path.join(dev, "vendor")).read().strip()
            except OSError:
                continue
            v = VENDOR_IDS.get(vid, "other")
            if (v, dev) not in found:
                found.append((v, dev))
    return found


class NoGpu:
    vendor, name, source = "none", "no GPU data", "-"

    def read(self):
        return {}


class NvidiaGpu:
    vendor, source = "nvidia", "NVML"

    def __init__(self):
        import pynvml  # nvidia-ml-py
        pynvml.nvmlInit()
        self.n = pynvml
        self.h = pynvml.nvmlDeviceGetHandleByIndex(0)
        name = pynvml.nvmlDeviceGetName(self.h)
        self.name = name.decode() if isinstance(name, bytes) else name

    def read(self):
        n, h, m = self.n, self.h, {}
        try:
            m["gpu"] = float(n.nvmlDeviceGetUtilizationRates(h).gpu)
            m["gpu_temp"] = float(n.nvmlDeviceGetTemperature(h, n.NVML_TEMPERATURE_GPU))
            mem = n.nvmlDeviceGetMemoryInfo(h)
            m["vram"] = mem.used * 100.0 / mem.total
        except Exception:
            pass
        try:
            m["gpu_power"] = n.nvmlDeviceGetPowerUsage(h) / 1000.0            # mW -> W
        except Exception:
            pass
        try:
            m["gpu_clock"] = float(n.nvmlDeviceGetClockInfo(h, n.NVML_CLOCK_GRAPHICS))  # MHz
        except Exception:
            pass
        return m


class AmdLinuxGpu:
    vendor, source = "amd", "amdgpu sysfs"

    def __init__(self, dev):
        self.dev = dev
        self.name = "AMD GPU (" + dev.split("/")[4] + ")"
        if not os.path.exists(os.path.join(dev, "gpu_busy_percent")):
            raise RuntimeError("amdgpu driver not exposing gpu_busy_percent")
        hw = glob.glob(os.path.join(dev, "hwmon", "hwmon*"))
        self.hwmon = hw[0] if hw else None

    def _f(self, *p):
        try:
            return float(open(os.path.join(*p)).read().strip())
        except (OSError, ValueError):
            return None

    def read(self):
        m = {}
        b = self._f(self.dev, "gpu_busy_percent")
        if b is not None:
            m["gpu"] = b
        if self.hwmon:
            # temp1 = edge, temp2 = junction (hotspot); use edge like most tools
            t = self._f(self.hwmon, "temp1_input")
            if t is not None:
                m["gpu_temp"] = t / 1000
            # board power in microwatts: power1_average on older cards, power1_input on RDNA3+
            p = self._f(self.hwmon, "power1_average") or self._f(self.hwmon, "power1_input")
            if p is not None:
                m["gpu_power"] = p / 1e6
            f = self._f(self.hwmon, "freq1_input")                            # sclk in Hz
            if f is not None:
                m["gpu_clock"] = f / 1e6
        used, total = self._f(self.dev, "mem_info_vram_used"), self._f(self.dev, "mem_info_vram_total")
        if used is not None and total:
            m["vram"] = used * 100 / total
        return m


class LhmGpu:
    source = "LibreHardwareMonitor"

    def __init__(self, lhm, vendor, name):
        self.lhm, self.vendor, self.name = lhm, vendor, name

    def read(self):
        d = self.lhm.read(self.vendor)
        return {k: d[k] for k in ("gpu", "gpu_temp", "gpu_power", "gpu_clock") if k in d}


def detect(lhm=None):
    gpus = list_gpus()
    vendors = [v for v, _ in gpus]
    names = {v: n for v, n in gpus}
    # Prefer a discrete GPU: NVIDIA, then AMD, then Intel
    if "nvidia" in vendors or not gpus:
        try:
            return NvidiaGpu()
        except Exception:
            pass
    if "amd" in vendors and sys.platform.startswith("linux"):
        for v, dev in gpus:
            if v == "amd":
                try:
                    return AmdLinuxGpu(dev)
                except Exception:
                    pass
    if lhm is not None and sys.platform == "win32":
        lhm_vendors = lhm.gpu_vendors()
        for v in ("nvidia", "amd", "intel"):
            if v in vendors or v in lhm_vendors:
                return LhmGpu(lhm, v, names.get(v, v.upper() + " GPU"))
    g = NoGpu()
    if gpus:
        g.name = gpus[0][1] + " (no reader: see guide)"
    return g
