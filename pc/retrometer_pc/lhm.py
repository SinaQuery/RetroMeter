# RetroMeter. Creator: Sina Jahanbakhsh
"""LibreHardwareMonitor reader (its Remote Web Server, Options > Remote Web Server, port 8085).

Gives CPU temperature, GPU load/temp for AMD and Intel (and NVIDIA), and NVMe/SSD temperature on Windows.
"""
import json
import time
import urllib.request


def _num(v):
    try:
        return float(str(v).split()[0].replace(",", "."))
    except (ValueError, IndexError):
        return None


class LhmClient:
    def __init__(self, url, timeout=0.4):
        self.url = url
        self.timeout = timeout
        self.ok = False
        self._retry_at = 0

    def sensors(self):
        """List of dicts: id, hw, group, name, value. Empty if LHM is not reachable."""
        if not self.ok and time.time() < self._retry_at:
            return []
        try:
            with urllib.request.urlopen(self.url, timeout=self.timeout) as r:
                tree = json.load(r)
            self.ok = True
        except Exception:
            self.ok = False
            self._retry_at = time.time() + 30
            return []
        out = []

        def walk(node, path):
            p = path + [node.get("Text", "")]
            kids = node.get("Children") or []
            if not kids and node.get("Value"):
                out.append({
                    "id": (node.get("SensorId") or "").lower(),
                    "hw": (p[2] if len(p) > 2 else "").lower(),
                    "group": (p[-2] if len(p) > 1 else "").lower(),
                    "name": p[-1].lower(),
                    "value": _num(node["Value"]),
                })
            for k in kids:
                walk(k, p)

        walk(tree, [])
        return [s for s in out if s["value"] is not None]

    # ---------- helpers ----------
    @staticmethod
    def _kind(s):
        """cpu / gpu-nvidia / gpu-amd / gpu-intel / storage / other"""
        i, hw = s["id"], s["hw"]
        if i.startswith(("/amdcpu", "/intelcpu")) or (not i and ("ryzen" in hw or "core i" in hw or "core ultra" in hw)):
            return "cpu"
        if i.startswith("/gpu-nvidia") or (not i and "nvidia" in hw):
            return "gpu-nvidia"
        if i.startswith(("/gpu-amd", "/atigpu")) or (not i and "radeon" in hw):
            return "gpu-amd"
        if i.startswith("/gpu-intel") or (not i and "intel" in hw and "graphics" in hw):
            return "gpu-intel"
        if i.startswith(("/nvme", "/hdd", "/ssd", "/storage")) or (not i and ("nvme" in hw or "ssd" in hw)):
            return "storage"
        return "other"

    @staticmethod
    def _pick(cands, prefer):
        for want in prefer:
            for s in cands:
                if want in s["name"]:
                    return s["value"]
        return cands[0]["value"] if cands else None

    def gpu_vendors(self, sensors=None):
        sensors = self.sensors() if sensors is None else sensors
        return sorted({self._kind(s)[4:] for s in sensors if self._kind(s).startswith("gpu-")})

    def read(self, gpu_vendor=None):
        ss = self.sensors()
        if not ss:
            return {}
        out = {}
        temp = lambda s: s["group"].startswith("temp") or "/temperature/" in s["id"]
        load = lambda s: s["group"] == "load" or "/load/" in s["id"]
        power = lambda s: s["group"].startswith("power") or "/power/" in s["id"]
        clock = lambda s: s["group"].startswith("clock") or "/clock/" in s["id"]

        cpu_t = [s for s in ss if self._kind(s) == "cpu" and temp(s)]
        out["cpu_temp"] = self._pick(cpu_t, ["package", "tctl/tdie", "tdie", "tctl", "core average", "ccd1", "core #1"])
        cpu = [s for s in ss if self._kind(s) == "cpu"]
        out["cpu_power"] = self._pick([s for s in cpu if power(s)], ["package", "cpu package", "cores"])
        # live clock = average of the per-core clocks ("Core #1".."Core #n"), skipping bus/effective
        cores = [s["value"] for s in cpu if clock(s) and "core #" in s["name"] and "effective" not in s["name"]]
        if cores:
            out["cpu_clock"] = sum(cores) / len(cores)

        vendors = [gpu_vendor] if gpu_vendor else ["nvidia", "amd", "intel"]
        for v in vendors:
            g = [s for s in ss if self._kind(s) == "gpu-" + v]
            if g:
                out["gpu"] = self._pick([s for s in g if load(s)], ["gpu core", "d3d 3d"])
                out["gpu_temp"] = self._pick([s for s in g if temp(s)], ["gpu core", "gpu temperature", "hot spot"])
                out["gpu_power"] = self._pick([s for s in g if power(s)], ["gpu package", "gpu power", "gpu board", "gpu core"])
                gc = [s for s in g if clock(s)]
                if gc:
                    out["gpu_clock"] = self._pick(gc, ["gpu core"])
                break

        st = [s for s in ss if self._kind(s) == "storage" and temp(s)]
        nv = [s for s in st if "/nvme" in s["id"] or "nvme" in s["hw"]]
        out["nvme_temp"] = self._pick(nv or st, ["composite", "temperature"])
        return {k: v for k, v in out.items() if v is not None}
