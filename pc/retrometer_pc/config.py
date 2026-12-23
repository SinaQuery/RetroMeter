# RetroMeter. Creator: Sina Jahanbakhsh
"""User settings. A future desktop app can load/save these instead of editing the file."""

# Order the values are sent to the board (M gpu ram cpu). Firmware 1.4+ routes them:
# CPU -> DAC A (A0 to GND), RAM -> DAC B, GPU -> DAC C. To move a meter, change METER_FOR there, not this.
METERS = ["gpu", "ram", "cpu"]

# Full-scale value for each metric (the needle hits the end stop at this value)
RANGES = {
    "cpu": (0, 100), "gpu": (0, 100), "ram": (0, 100), "vram": (0, 100),
    "cpu_temp": (30, 95), "gpu_temp": (30, 90), "nvme_temp": (25, 80),
    "net_down": (0, 100), "net_up": (0, 20),        # Mbit/s
    "disk": (0, 200), "disk_busy": (0, 100),
    "cpu_power": (0, 150), "gpu_power": (0, 300),    # W
}

# LCD pages (16x2), one per position of the 3-way page switch. Each page is (line1, line2).
# The PC sends all three every update and the board shows the one the switch selects.
# Placeholders: any metric name (see --list), plus {down}/{up} arrows, {net_down_s}/{net_up_s}
# (auto-scaled rates like "12.3Mb"), {net_rx_total_s}/{net_tx_total_s} (data since boot like
# "12.3GB"), {cpu_ghz}/{gpu_ghz} (clocks in GHz). ° becomes the LCD degree sign. Missing values show --.
LCD_SWITCH_PAGES = {
    "center": ("CPU {cpu_temp:2.0f}° GPU {gpu_temp:2.0f}°C",       # temperatures
               "NVMe {nvme_temp:2.0f}°C"),
    "left":   ("{down}{net_down_s}  {up}{net_up_s}",             # network: speed now
               "{down}{net_rx_total_s}  {up}{net_tx_total_s}"),  #          data since boot
    "right":  ("C:{cpu_power:3.0f}W G:{gpu_power:3.0f}W",         # power draw
               "C:{cpu_ghz:4.2f} G:{gpu_ghz:4.2f}GHz"),           # clocks (spot throttling)
}

# Backlight LEDs (logo + 3 meters, named "filament" in the code): "load" = brighter with max(CPU, GPU); "steady" = fixed
FILAMENT_MODE = "load"
FILAMENT_MIN, FILAMENT_MAX = 50, 255   # 0..255 range used by the effects, scaled under the cap below
# Hard brightness cap, stored in the firmware: nothing (warm-up, breathing, load) goes above it.
# 60 = 60 % of full PWM, about 10 mA average per LED with 100 ohm each. 100 is safe for these LEDs.
FILAMENT_CAP_PERCENT = 60

# Disk LED reaches full flicker at this busy % or MB/s, whichever comes first
DISK_LED_FULL_BUSY = 60
DISK_LED_FULL_MBS = 50

UPDATE_HZ = 5
LHM_URL = "http://localhost:8085/data.json"
