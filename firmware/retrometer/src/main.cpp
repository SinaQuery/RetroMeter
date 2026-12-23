/*
  RetroMeter firmware  v1.6
  Creator: Sina Jahanbakhsh
  ESP32-C3 Super Mini  ->  3x MCP4725 (VU meters, 0-5 V)  +  LCD1602 (HW-61 / PCF8574)  +  4 backlight LEDs (PWM)
  ("filament" in this code = the backlight LEDs: logo + 3 meters, 100R each, joined minus to the 2N2222)
  + 3-position page switch (ON-OFF-ON toggle) read on one ADC pin

  Meters (v1.4: CPU and GPU swapped)
    meter 1 = DAC A (A0 to GND)     -> CPU
    meter 2 = DAC B (A0 on GPIO3)   -> RAM
    meter 3 = DAC C (A0 on GPIO0)   -> GPU   (v1.5: moved from GPIO4, that pin is faulty on this board)

  PlatformIO: this file is src/main.cpp; the library comes from lib_deps in platformio.ini.
  Arduino IDE settings
    Board:            "ESP32C3 Dev Module"   (esp32 core by Espressif, 2.x or 3.x)
    USB CDC On Boot:  Enabled                (so Serial = the native USB port)
    Flash Mode:       DIO (if upload fails with QIO)
  Library:            "LiquidCrystal I2C" by Frank de Brabander (Library Manager)

  MCP4725 address trick (all three boards are the same 0x60/0x61 variant):
    DAC A: A0 tied to GND            -> always 0x60
    DAC B: A0 driven by SEL_B pin
    DAC C: A0 driven by SEL_C pin
    write A : B=HIGH C=HIGH, talk to 0x60  (only A answers)
    write B : B=HIGH C=LOW,  talk to 0x61  (only B answers)
    write C : B=LOW  C=HIGH, talk to 0x61  (only C answers)
  Each MCP4725 holds its output between writes, so this costs nothing.

  Serial protocol (115200, any baud works on native USB), one command per line, '\n' terminated:
    M gpu ram cpu  meter targets in permille 0..1000 (METER_FOR below picks the meter for each value)
    L1 / L2 text   LCD page 0 (switch CENTRE, temperatures), line 1 / 2
                   (16 chars; byte 0xDF = degree sign, 0x01 = down arrow, 0x02 = up arrow)
    L3 / L4 text   LCD page 1 (switch LEFT, network), line 1 / 2
    L5 / L6 text   LCD page 2 (switch RIGHT, power + clocks), line 1 / 2
                   The PC sends all three pages every update, so flipping the switch is instant.
    P n            force LCD page n (0..2); P -1 = follow the switch again (default)
    F n            backlight brightness 0..255 (scaled under the cap below)
    E mode speed   backlight effect, speed 1..10 (v1.6). Not saved: back to E 0 when the PC goes quiet.
                   0 = follow F (default), 1 = breathing, 2 = heartbeat, 3 = candle, 4 = slow blink,
                   5 = activity pulse (F = PC load, pulses faster when busier)
    V              report the backlight: "LIGHT effect level(0..1000) cap duty hz"
    X n            backlight brightness cap in percent 1..100 (default 60), saved to flash
    D n            disk activity 0..1000 (drives the flickering disk LED)
    B 0|1          LCD backlight off/on
    C i code       set full-scale DAC code (0..4095) for meter i (1..3 = DAC A..C), saved to flash
    Z i code       set zero DAC code for meter i, saved to flash
    R i code       raw: hold meter i at a DAC code for 30 s (calibration)
    T              needle sweep test
    ?              identify -> "RETROMETER 1.6", then "PAGE n"
    I              I2C scan: lists the addresses that answer and the LCD address found at start-up
  Board -> PC:     "PAGE n" whenever the shown page changes (switch or P command)
  If nothing arrives for 3 s the needles fall to zero and the LCD says "Waiting for PC".
*/

#include <Arduino.h>
#include <Wire.h>
#include <LiquidCrystal_I2C.h>
#include <Preferences.h>

// ---------- pins (ESP32-C3 Super Mini) ----------
// Avoid GPIO2/8/9 (boot straps) and 18/19 (USB).
const int PIN_SDA      = 5;
const int PIN_SCL      = 6;
const int PIN_SEL_B    = 3;   // -> level shifter -> DAC B A0
const int PIN_SEL_C    = 0;   // -> level shifter -> DAC C A0 (was GPIO4: damaged, leave it unconnected)
const int PIN_FILAMENT = 7;   // -> 470R -> 2N2222 base (10k base to GND), collector = joined LED minus
const int PIN_DISK     = 10;  // -> 330R -> disk activity LED -> GND
const int PIN_PAGE_SW  = 1;   // ADC1_CH1: 10k/10k divider + ON-OFF-ON toggle (see docs/BUILD.md)

// Page switch: centre (open) = 1.65 V, one side shorts the pin to GND, the other to 3V3.
// GND side -> page 1 (network), 3V3 side -> page 2 (power). If left/right come out swapped,
// set this to true (or swap the two outer wires on the switch).
const bool     SWITCH_REVERSED = false;
const uint16_t SW_LOW_MV  = 700;    // below: GND side
const uint16_t SW_HIGH_MV = 2300;   // above: 3V3 side (the ADC saturates around 2.5-2.9 V, fine)
const uint8_t  SW_STABLE_TICKS = 5; // same reading 5x at 10 ms = 50 ms debounce

// Which meter shows each value of the "M gpu ram cpu" command (0 = DAC A, 1 = DAC B, 2 = DAC C).
// Calibration (C/Z/R) belongs to the DAC and its meter, so changing this does not mix it up.
const uint8_t METER_FOR[3] = {2, 1, 0};   // GPU -> DAC C, RAM -> DAC B, CPU -> DAC A

const uint8_t DAC_LO = 0x60, DAC_HI = 0x61;
const uint32_t TIMEOUT_MS = 3000;

LiquidCrystal_I2C *lcd = nullptr;
uint8_t  lcdAddr = 0;            // 0 = no LCD found at start-up
Preferences prefs;

float    cur[3]    = {0, 0, 0};     // current needle position, permille
float    target[3] = {0, 0, 0};
uint16_t fullCode[3] = {4095, 4095, 4095};
uint16_t zeroCode[3] = {0, 0, 0};
int      rawMeter = -1; uint16_t rawCode = 0; uint32_t rawUntil = 0;
uint8_t  filament = 0;
float    lightOut = 0;           // backlight level now, 0..1 before the cap
uint8_t  effect = 0;             // "E" command, see the protocol above
uint8_t  effectSpeed = 5;        // 1..10
uint8_t  filamentCap = 60;      // percent of full PWM, never exceeded (warm-up, breathing, PC value)
int      diskLevel = 0;          // 0..1000
uint32_t lastRx = 0;
bool     linked = false;
String   rxBuf;
char     lines[3][2][17];        // [page][line]: 0 = temps (centre), 1 = network (left), 2 = power (right)
int      page = 0;               // page on the LCD now
int      swPage = 0;             // debounced switch position
int      forcedPage = -1;        // set by "P n", -1 = follow the switch
bool     lcdDirty = true;

// ---------- DAC ----------
void selectDac(int i) {
  digitalWrite(PIN_SEL_B, i == 2 ? LOW : HIGH);
  digitalWrite(PIN_SEL_C, i == 1 ? LOW : HIGH);
  delayMicroseconds(10);
}

void dacWrite(int i, uint16_t code) {
  if (code > 4095) code = 4095;
  selectDac(i);
  Wire.beginTransmission(i == 0 ? DAC_LO : DAC_HI);
  Wire.write((uint8_t)((code >> 8) & 0x0F));   // fast mode, normal power
  Wire.write((uint8_t)(code & 0xFF));
  Wire.endTransmission();
}

uint16_t permilleToCode(int i, float p) {
  if (p < 0) p = 0; if (p > 1000) p = 1000;
  return zeroCode[i] + (uint16_t)((fullCode[i] - zeroCode[i]) * p / 1000.0f + 0.5f);
}

// ---------- filament PWM (core 2.x and 3.x) ----------
const uint8_t PWM_BITS = 10;     // smooth fades; 11 bits is too many at 20 kHz on the C3 (the setup fails)
void pwmInit() {
#if ESP_ARDUINO_VERSION_MAJOR >= 3
  ledcAttach(PIN_FILAMENT, 20000, PWM_BITS);
#else
  ledcSetup(0, 20000, PWM_BITS);
  ledcAttachPin(PIN_FILAMENT, 0);
#endif
}
void pwmWrite(float level) {                         // 0..1
  level = constrain(level, 0.0f, 1.0f);
  uint32_t v = (uint32_t)(level * filamentCap / 100.0f * ((1 << PWM_BITS) - 1) + 0.5f);   // brightness cap
#if ESP_ARDUINO_VERSION_MAJOR >= 3
  ledcWrite(PIN_FILAMENT, v);
#else
  ledcWrite(0, v);
#endif
}

// Level 0..1 of the running effect. Called every tick; dt in seconds.
float effectLevel(float dt) {
  static float phase = 0;                            // 0..1 position in the cycle
  static float candle = 0.7f, candleTo = 0.7f;
  static float candleHold = 0;
  float sp = effectSpeed / 5.0f;                     // 0.2 .. 2, 1 = normal
  float rate;                                        // cycles per second
  switch (effect) {
    case 1:  rate = 0.25f * sp; break;
    case 2:  rate = 0.9f * sp; break;
    case 4:  rate = 0.7f * sp; break;                // at most 1.4 blinks per second
    case 5:  rate = (0.2f + 1.0f * filament / 255.0f) * sp; break;
    default: rate = 0; break;
  }
  phase += rate * dt;
  phase -= floorf(phase);
  float wave = 0.5f - 0.5f * cosf(phase * 2 * PI);   // 0..1..0
  switch (effect) {
    case 1: return 0.04f + 0.96f * wave * wave;      // squared: looks even to the eye
    case 2: {
      float a = (phase - 0.12f) / 0.055f, b = (phase - 0.36f) / 0.075f;
      return 0.08f + 0.92f * expf(-a * a) + 0.55f * expf(-b * b);
    }
    case 3:
      candleHold -= dt;
      if (candleHold <= 0) {
        candleTo = random(100) < 12 ? random(20, 45) / 100.0f : random(55, 101) / 100.0f;
        candleHold = random(40, 160) / 1000.0f / sp;
      }
      candle += (candleTo - candle) * fminf(1.0f, dt * 14 * sp);
      return candle;
    case 4: return phase < 0.5f ? 1.0f : 0.0f;
    case 5: return 0.12f + 0.88f * wave * wave;
    default: return filament / 255.0f;
  }
}

// ---------- LCD ----------
void setLine(int p, int l, const String &s) {
  char *dst = lines[p][l];
  for (int k = 0; k < 16; k++) dst[k] = k < (int)s.length() ? s[k] : ' ';
  dst[16] = 0;
  if (p == page) lcdDirty = true;
}
void setAllPages(const String &a, const String &b) {
  for (int p = 0; p < 3; p++) { setLine(p, 0, a); setLine(p, 1, b); }
}

// ---------- page switch ----------
int readSwitchRaw() {
  uint32_t mv = analogReadMilliVolts(PIN_PAGE_SW);
  int p = mv < SW_LOW_MV ? 1 : mv > SW_HIGH_MV ? 2 : 0;
  if (SWITCH_REVERSED && p) p = 3 - p;
  return p;
}
void updatePage() {
  static int cand = -1;
  static uint8_t count = 0;
  int r = readSwitchRaw();
  if (r != cand) { cand = r; count = 0; }
  else if (count < SW_STABLE_TICKS) count++;
  if (count >= SW_STABLE_TICKS) swPage = cand;   // also ignores the lever passing through centre
  int want = forcedPage >= 0 ? forcedPage : swPage;
  if (want != page) {
    page = want;
    lcdDirty = true;
    Serial.printf("PAGE %d\n", page);
  }
}

void lcdInit() {
  uint8_t addrs[] = {0x27, 0x3F, 0x20, 0x38};       // PCF8574 / PCF8574A
  for (uint8_t a : addrs) {
    Wire.beginTransmission(a);
    if (Wire.endTransmission() == 0) {
      lcdAddr = a;
      lcd = new LiquidCrystal_I2C(a, 16, 2);
      lcd->init();
      lcd->backlight();
      uint8_t down[8] = {0x04, 0x04, 0x04, 0x04, 0x15, 0x0E, 0x04, 0x00};
      uint8_t up[8]   = {0x04, 0x0E, 0x15, 0x04, 0x04, 0x04, 0x04, 0x00};
      lcd->createChar(1, down);
      lcd->createChar(2, up);
      return;
    }
  }
}

void lcdUpdate() {
  if (!lcd || !lcdDirty) return;
  lcd->setCursor(0, 0); lcd->print(lines[page][0]);
  lcd->setCursor(0, 1); lcd->print(lines[page][1]);
  lcdDirty = false;
}

// ---------- calibration storage ----------
void loadCal() {
  prefs.begin("retrometer", true);
  for (int i = 0; i < 3; i++) {
    fullCode[i] = prefs.getUShort(("f" + String(i)).c_str(), 4095);
    zeroCode[i] = prefs.getUShort(("z" + String(i)).c_str(), 0);
  }
  filamentCap = constrain(prefs.getUChar("cap", 60), 1, 100);
  prefs.end();
}
void saveCal() {
  prefs.begin("retrometer", false);
  for (int i = 0; i < 3; i++) {
    prefs.putUShort(("f" + String(i)).c_str(), fullCode[i]);
    prefs.putUShort(("z" + String(i)).c_str(), zeroCode[i]);
  }
  prefs.putUChar("cap", filamentCap);
  prefs.end();
}

// ---------- sweep ----------
void sweep() {
  for (int p = 0; p <= 1000; p += 20) { for (int i = 0; i < 3; i++) dacWrite(i, permilleToCode(i, p)); delay(12); }
  delay(300);
  for (int p = 1000; p >= 0; p -= 20) { for (int i = 0; i < 3; i++) dacWrite(i, permilleToCode(i, p)); delay(12); }
  for (int i = 0; i < 3; i++) cur[i] = 0;
}

// ---------- commands ----------
void handle(String s) {
  s.trim();
  if (!s.length()) return;
  char c = s[0];
  if (c == 'L' && s.length() >= 2 && s[1] >= '1' && s[1] <= '6') {
    String t = s.length() > 3 ? s.substring(3) : "";
    int n = s[1] - '1';                       // L1/L2 -> page 0, L3/L4 -> 1, L5/L6 -> 2
    setLine(n / 2, n % 2, t);
  } else if (c == 'P') {
    int v = s.substring(1).toInt();
    forcedPage = (v >= 0 && v <= 2) ? v : -1;
  } else if (c == 'M') {
    float a = 0, b = 0, d = 0;
    sscanf(s.c_str() + 1, "%f %f %f", &a, &b, &d);
    target[METER_FOR[0]] = a; target[METER_FOR[1]] = b; target[METER_FOR[2]] = d;
  } else if (c == 'F') {
    filament = constrain(s.substring(1).toInt(), 0, 255);
  } else if (c == 'E') {
    int mode = 0, sp = 5;
    sscanf(s.c_str() + 1, "%d %d", &mode, &sp);
    effect = (mode >= 0 && mode <= 5) ? mode : 0;
    effectSpeed = constrain(sp, 1, 10);
  } else if (c == 'V') {
#if ESP_ARDUINO_VERSION_MAJOR >= 3
    uint32_t hz = ledcReadFreq(PIN_FILAMENT), duty = ledcRead(PIN_FILAMENT);
#else
    uint32_t hz = ledcReadFreq(0), duty = ledcRead(0);
#endif
    Serial.printf("LIGHT %u %d %u %u %u\n", effect, (int)(lightOut * 1000), filamentCap, (unsigned)duty, (unsigned)hz);
  } else if (c == 'X') {
    uint8_t v = constrain(s.substring(1).toInt(), 1, 100);
    if (v != filamentCap) { filamentCap = v; saveCal(); }
    Serial.printf("CAP %u%%\n", filamentCap);
  } else if (c == 'D') {
    diskLevel = constrain(s.substring(1).toInt(), 0, 1000);
  } else if (c == 'B') {
    if (lcd) { if (s.substring(1).toInt()) lcd->backlight(); else lcd->noBacklight(); }
  } else if (c == 'C' || c == 'Z' || c == 'R') {
    int i = 0, code = 0;
    sscanf(s.c_str() + 1, "%d %d", &i, &code);
    if (i < 1 || i > 3) return;
    code = constrain(code, 0, 4095);
    if (c == 'C') { fullCode[i - 1] = code; saveCal(); }
    if (c == 'Z') { zeroCode[i - 1] = code; saveCal(); }
    if (c == 'R') { rawMeter = i - 1; rawCode = code; rawUntil = millis() + 30000; }
    Serial.printf("CAL %d zero=%u full=%u\n", i, zeroCode[i - 1], fullCode[i - 1]);
  } else if (c == 'T') {
    sweep();
  } else if (c == '?') {
    Serial.println("RETROMETER 1.6");
    Serial.printf("PAGE %d\n", page);
  } else if (c == 'I') {
    Serial.printf("I2C lcd=0x%02X found:", lcdAddr);
    for (uint8_t a = 0x08; a < 0x78; a++) {
      Wire.beginTransmission(a);
      if (Wire.endTransmission() == 0) Serial.printf(" 0x%02X", a);
    }
    Serial.println();
  }
}

void readSerial() {
  while (Serial.available()) {
    char ch = (char)Serial.read();
    if (ch == '\n') {
      handle(rxBuf); rxBuf = "";
      lastRx = millis();
      if (!linked) { linked = true; }
    } else if (ch != '\r' && rxBuf.length() < 64) {
      rxBuf += ch;
    }
  }
}

// ---------- main ----------
void setup() {
  Serial.begin(115200);
#if ARDUINO_USB_CDC_ON_BOOT
  Serial.setTxTimeoutMs(0);   // never block if the PC isn't reading
#endif
  pinMode(PIN_SEL_B, OUTPUT);
  pinMode(PIN_SEL_C, OUTPUT);
  pinMode(PIN_DISK, OUTPUT);
  digitalWrite(PIN_DISK, LOW);
  analogReadResolution(12);           // default attenuation (11/12 dB) reads up to ~2.5 V, enough
  swPage = page = readSwitchRaw();
  Wire.begin(PIN_SDA, PIN_SCL, 100000);
  pwmInit();
  loadCal();
  lcdInit();
  setAllPages("  RetroMeter    ", "  warming up... ");
  lcdUpdate();
  for (int v = 0; v <= 120; v += 2) { pwmWrite(v / 255.0f); delay(15); }   // tube-style warm up
  sweep();
  setAllPages("  RetroMeter    ", " Waiting for PC ");
}

void loop() {
  static uint32_t tick = 0;
  readSerial();

  uint32_t now = millis();
  if (now - tick < 10) return;    // 100 Hz update
  tick = now;

  bool alive = linked && (now - lastRx < TIMEOUT_MS);
  if (linked && !alive) {
    linked = false;
    for (int i = 0; i < 3; i++) target[i] = 0;
    diskLevel = 0;
    effect = 0;
    setAllPages("  RetroMeter    ", " Waiting for PC ");
  }

  updatePage();

  // needle ballistics: quick attack, slow release (VU-ish)
  for (int i = 0; i < 3; i++) {
    float k = target[i] > cur[i] ? 0.20f : 0.06f;
    cur[i] += (target[i] - cur[i]) * k;
    if (rawMeter == i && now < rawUntil) dacWrite(i, rawCode);
    else dacWrite(i, permilleToCode(i, cur[i]));
  }

  // backlight: the chosen effect, or slow "breathing" while idle
  float want = effectLevel(0.01f);
  if (!alive) want = (40 + 35 * (1 + sinf(now / 1200.0f))) / 255.0f;
  float step = (alive && effect) ? 0.06f : 1 / 255.0f;   // no hard jumps when the effect changes
  lightOut += constrain(want - lightOut, -step, step);
  pwmWrite(lightOut);

  // disk LED: random short blinks, more often the busier the disk (like a real HDD light)
  static uint8_t diskHold = 0;
  if (diskHold) diskHold--;
  else if (diskLevel > 0 && (int)random(1000) < 150 + diskLevel * 85 / 100) diskHold = 2 + random(4);
  digitalWrite(PIN_DISK, diskHold ? HIGH : LOW);

  static uint32_t lcdTick = 0;
  if (now - lcdTick > 100) { lcdTick = now; lcdUpdate(); }
}
