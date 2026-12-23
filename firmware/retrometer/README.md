# RetroMeter firmware

**Creator:** Sina Jahanbakhsh

Firmware 1.6 for the ESP32-C3 Super Mini. It drives three MCP4725 DACs (the meters), an LCD1602, four backlight LEDs and
the disk light, and reads the page switch. The code is in `src/main.cpp`. Wiring is in the
[build guide](../../docs/BUILD.md).

## Pins

| Pin | Use |
|---|---|
| GPIO5, GPIO6 | I2C SDA, SCL |
| GPIO3 | Select DAC B (RAM) |
| GPIO0 | Select DAC C (GPU) |
| GPIO7 | Backlight PWM, to the 2N2222 |
| GPIO10 | Disk light |
| GPIO1 | LCD page switch (analog) |

## Build and upload

With PlatformIO, in this folder:

```
pio run -t upload
```

The LCD library downloads by itself. Close the RetroMeter app or script first, because only one program can use the port.
If the upload does not start, hold BOOT, tap RESET, release BOOT and try again.

With the Arduino IDE:

1. Install **esp32 by Espressif** in Boards Manager and **LiquidCrystal I2C** (Frank de Brabander) in Library Manager.
2. Open `retrometer.ino`. It is only a stub, and the IDE compiles `src/main.cpp` with it.
3. Choose **ESP32C3 Dev Module** and set **USB CDC On Boot: Enabled**. Set Flash Mode to DIO if QIO fails.

The IDE route has not been tested with version 1.6.

## Commands

Plain text at 115200 baud, one command per line. Opening the port can restart the board, so wait about 3 seconds.
Meter 1 is DAC A (CPU), 2 is DAC B (RAM) and 3 is DAC C (GPU).

| Command | What it does |
|---|---|
| `?` | Answers `RETROMETER 1.6` and the current page |
| `M gpu ram cpu` | Meter values, 0 to 1000 each |
| `L1 text` to `L6 text` | LCD lines: 1 and 2 centre page, 3 and 4 network, 5 and 6 power |
| `P n` | Force page 0 to 2. `P -1` follows the switch again |
| `F n` | Backlight brightness, 0 to 255 |
| `E mode speed` | Effect: 0 follow `F`, 1 breathing, 2 heartbeat, 3 candle, 4 slow blink, 5 activity. Speed 1 to 10 |
| `X n` | Brightness limit in percent (first value 60), saved |
| `V` | Reports the backlight: effect, level, limit, PWM duty and frequency |
| `D n` | Disk activity, 0 to 1000 |
| `B 0` or `B 1` | LCD backlight off or on |
| `R i code` | Hold meter i at a DAC code (0 to 4095) for 30 seconds |
| `C i code` | Full-scale code for meter i, saved |
| `Z i code` | Zero code for meter i, saved |
| `T` | Needle sweep |
| `I` | Lists the I2C addresses that answer |

In LCD text, byte 0xDF is the degree sign, 0x01 the down arrow and 0x02 the up arrow. The board sends `PAGE n` whenever the
page changes. If nothing arrives for 3 seconds, the needles drop to zero and the LCD says "Waiting for PC".

## Versions

| Version | Change |
|---|---|
| 1.6 | Backlight effects (`E`) and backlight report (`V`) |
| 1.5 | GPU select moved from GPIO4 to GPIO0, I2C scan (`I`) |
| 1.4 | CPU and GPU meters swapped |
