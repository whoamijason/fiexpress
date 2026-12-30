# FiExpress
## Comprehensive Attendance & Time Tracking System
FiExpress is a complete workforce attendance management solution combining IoT hardware and enterprise software. It tracks check-ins and check-outs using RFID cards alongside an administrative web platform, delivering real-time statistics, incident management, and security alerts via Telegram.

## Key Features

### Web Panel (Frontend)

* Modern Design: Responsive dark Glassmorphism UI.

* Workforce Management: Full CRUD for employees, departments, roles, shifts, and schedules.

* Interactive Dashboard: Real-time charts (Chart.js) covering punctuality, overtime, and absences.

* Reports: Dynamic tables with advanced filtering and Excel data export.

* Security: Cookie-based authentication with role-based access control (Admin, Supervisor, Employee).

### Backend API

* Business Logic: Automatic calculation of daily attendance statuses (Normal, Delay, Overtime, Absent).

* Telegram Integration: Immediate alerts to administrators on unauthorized clock-in attempts or unknown cards.

* Capture Mode: Remotely register new RFID cards directly from the web dashboard.

### IoT Hardware

* Fast Clock-In: Mifare RFID card scanning (RC522).

* Immediate Feedback: OLED screen showing live time, connection state, and clock-in result.

* Indicators: Dual LED and buzzer system for visual and audible feedback.

* Connectivity: Automatic NTP time synchronization and HTTP communication with the API.

## System Architecture

### Client-server architecture with IoT integration:

* ESP32 Device: Reads the RFID card and sends HTTP requests to the server.

* API (.NET 8): Receives the request, validates the card against SQL Server, records the clock entry, and returns the status.

* Telegram Bot: Whenever an invalid card is scanned or a security error occurs, the backend immediately notifies the administrator chat.

* Web Client: Consumes the API to display updated real-time data.

### Technology Stack

```plaintext
+---------------+-----------------------+------------------------------------------------------------------+
|     LAYER     |      TECHNOLOGY       |                             DETAILS                              |
+---------------+-----------------------+------------------------------------------------------------------+
| Backend       | .NET 8.0 (C#)         | ASP.NET Core Web API, Entity Framework Core 9                    |
+---------------+-----------------------+------------------------------------------------------------------+
| Database      | SQL Server            | Relational, Code-First (or adaptable Database-First)             |
+---------------+-----------------------+------------------------------------------------------------------+
| Frontend      | HTML5 / JS / CSS3     | Bootstrap 5.3, TailwindCSS (Login), Chart.js, SweetAlert2        |
+---------------+-----------------------+------------------------------------------------------------------+
| Firmware      | C++ (Arduino IDE)     | Libraries: MFRC522, Adafruit GFX/SSD1306, ArduinoJson            |
+---------------+-----------------------+------------------------------------------------------------------+
| Hardware      | ESP32 DevKit V1       | RC522 RFID Module, 0.96" I2C OLED Display                        |
+---------------+-----------------------+------------------------------------------------------------------+
```

## Hardware (ESP32)

### Wiring Diagram

```plaintext
+------------------+---------------------------+------------------------+
|    COMPONENT     |       COMPONENT PIN       |     ESP32 PIN (GPIO)   |
+------------------+---------------------------+------------------------+
|    RFID RC522    | SDA (SS)                  | GPIO 5                 |
|                  | SCK                       | GPIO 18                |
|                  | MOSI                      | GPIO 23                |
|                  | MISO                      | GPIO 19                |
|                  | RST                       | GPIO 15                |
+------------------+---------------------------+------------------------+
|     I2C OLED     | SDA                       | GPIO 21                |
|                  | SCL                       | GPIO 22                |
+------------------+---------------------------+------------------------+
|   PERIPHERALS    | Green LED                 | GPIO 2  (220 ohm res.) |
|                  | Red LED                   | GPIO 4  (220 ohm res.) |
|                  | Buzzer                    | GPIO 13                |
+------------------+---------------------------+------------------------+
```

Note: All components operate at 3.3V. Supplying 5V may damage the RFID reader.

## Installation & Deployment

### Clone the repository

```bash
git clone https://github.com/whoamijason/fiexpress.git
cd fiexpress
```

### Prerequisites

* .NET 8.0 SDK

* SQL Server (LocalDB or full instance)

* Arduino IDE (with ESP32 board support)

* Visual Studio 2022 or VS Code

### Backend Configuration (`appsettings.json`)

Edit `fiexpress/appsettings.json` with your credentials:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=YOUR_SERVER;Database=db_fiexpress;User Id=sa;Password=YOUR_PASSWORD;..."
},
"JwtSettings": {
  "SecretKey": "YOUR_SECRET_KEY"
},
"TelegramSettings": {
  "BotToken": "YOUR_TELEGRAM_BOT_TOKEN",
  "AdminChatIds": [ 123456789 ]
}
```

### Flashing the ESP32

* Load the sketch below into the Arduino IDE.

* Install the required libraries: `MFRC522`, `Adafruit SSD1306`, `ArduinoJson`.

* Edit the configuration variables in the code:
```cpp
const char* ssid = "WIFI_SSID";
const char* password = "WIFI_PASSWORD";
const char* serverIP = "192.168.1.X"; // Local IP of the PC running .NET
const int serverPort = 5181; // HTTP port (non-HTTPS for basic ESP32 setup)
```

### Complete ESP32 Firmware Sketch:
```cpp
#include <SPI.h>
#include <MFRC522.h>
#include <WiFi.h>
#include <HTTPClient.h>
#include <ArduinoJson.h>
#include <Wire.h>
#include <Adafruit_GFX.h>
#include <Adafruit_SSD1306.h>
#include <time.h>

// Pin definitions according to the wiring diagram
#define RST_PIN 15
#define SS_PIN 5
#define LED_GREEN 2
#define LED_RED 4
#define BUZZER 13

// OLED configuration
#define OLED_SDA 21
#define OLED_SCL 22
#define SCREEN_WIDTH 128
#define SCREEN_HEIGHT 64
#define OLED_RESET -1

// WiFi and server credentials
const char* ssid = "XXXXX";
const char* password = "XXXXXX";
const char* serverIP = "192.168.1.XXX";
const int serverPort = 5181;

// NTP time configuration
const char* ntpServer = "pool.ntp.org";
const long gmtOffset_sec = -21600;  // GMT-6 for El Salvador
const int daylightOffset_sec = 0;

// Hardware objects
MFRC522 mfrc522(SS_PIN, RST_PIN);
Adafruit_SSD1306 display(SCREEN_WIDTH, SCREEN_HEIGHT, &Wire, OLED_RESET);

// Timing variables
unsigned long lastUpdate = 0;
bool animationActive = false;

// ==================== FUNCTION DECLARATIONS ====================

// WiFi functions
void connectWiFi();
void showConnectingWiFi();
void showWiFiConnected();
void showWiFiError();

// Enhanced OLED display functions
void showClockScreen();
void showReadingCard();
void showProcessing();
void showAccessGranted();
void showAccessDenied();
void showClockError();
void drawWiFiIcon(int x, int y, bool connected);
void drawRFIDIcon(int x, int y);
void drawCheckmark(int x, int y);
void drawXMark(int x, int y);
void loadingAnimation(int cycles);

// Enhanced buzzer sound functions
void playAcceptSound();
void playDeniedSound();
void playErrorSound();
void playWiFiConnectedSound();
void playIdleBeep();

// RFID functions
String readUID();
bool verifyCard(String uid);
bool recordAttendance(String uid);
void sendToCapture(String uid);
void processCard(String uid);

// Telegram functions
bool notifyTelegram(String uid, String type, String employeeName = "");
bool testTelegramConnection();

void setup() {
  Serial.begin(115200);

  // Configure pins
  pinMode(LED_GREEN, OUTPUT);
  pinMode(LED_RED, OUTPUT);
  pinMode(BUZZER, OUTPUT);
  digitalWrite(BUZZER, LOW);

  // Initialize SPI for RFID
  SPI.begin();
  mfrc522.PCD_Init();

  // Initialize OLED
  Wire.begin(OLED_SDA, OLED_SCL);
  if (!display.begin(SSD1306_SWITCHCAPVCC, 0x3C)) {
    Serial.println("Failed to initialize OLED display");
    for (;;);
  }

  Serial.println("OLED initialized successfully");

  display.clearDisplay();
  display.setTextColor(SSD1306_WHITE);
  display.display();

  // Connect to WiFi with animated status
  connectWiFi();

  // Configure NTP server for live time
  configTime(gmtOffset_sec, daylightOffset_sec, ntpServer);
  delay(2000);

  // Initial Telegram connectivity test
  Serial.println("Running initial Telegram test...");
  if (testTelegramConnection()) {
    Serial.println("Telegram test succeeded");
  } else {
    Serial.println("Telegram test failed");
  }

  // Show initial clock screen
  showClockScreen();
}

void loop() {
  // Refresh clock screen every 5 seconds
  if (millis() - lastUpdate > 5000 && !animationActive) {
    showClockScreen();
    lastUpdate = millis();
  }

  // Subtle green LED heartbeat every 10 seconds (system active)
  static unsigned long lastBlink = 0;
  if (millis() - lastBlink > 10000) {
    digitalWrite(LED_GREEN, HIGH);
    delay(50);
    digitalWrite(LED_GREEN, LOW);
    lastBlink = millis();
  }

  // Subtle beep every 30 seconds to indicate active standby
  static unsigned long lastBeep = 0;
  if (millis() - lastBeep > 30000) {
    playIdleBeep();
    lastBeep = millis();
  }

  if (!mfrc522.PICC_IsNewCardPresent()) return;
  if (!mfrc522.PICC_ReadCardSerial()) return;

  animationActive = true;
  String uid = readUID();
  Serial.println("Card detected: " + uid);

  showReadingCard();
  processCard(uid);

  mfrc522.PICC_HaltA();
  animationActive = false;
  delay(500);
  showClockScreen();
}

// ==================== ENHANCED OLED SCREEN FUNCTIONS ====================

void showClockScreen() {
  struct tm timeinfo;
  if (!getLocalTime(&timeinfo)) {
    // Fallback welcome screen if NTP time is unavailable
    display.clearDisplay();
    display.setTextSize(2);
    display.setCursor(4, 15);
    display.println("ATTENDANCE");
    display.setCursor(28, 35);
    display.println("SYSTEM");
    display.setTextSize(1);
    display.setCursor(25, 52);
    display.println("Tap your card");
    display.display();
    return;
  }

  display.clearDisplay();

  // Top decorative divider line
  display.drawLine(0, 8, 127, 8, SSD1306_WHITE);

  // RFID icon in top-left corner
  drawRFIDIcon(2, 0);

  // WiFi icon in top-right corner
  drawWiFiIcon(108, 0, WiFi.status() == WL_CONNECTED);

  // Large centered clock
  display.setTextSize(3);
  char timeStr[6];
  strftime(timeStr, 6, "%H:%M", &timeinfo);
  int16_t x1, y1;
  uint16_t w, h;
  display.getTextBounds(timeStr, 0, 0, &x1, &y1, &w, &h);
  display.setCursor((128 - w) / 2, 18);
  display.print(timeStr);

  // Small centered date
  display.setTextSize(1);
  char dateStr[20];
  strftime(dateStr, 20, "%m/%d/%Y", &timeinfo);
  display.getTextBounds(dateStr, 0, 0, &x1, &y1, &w, &h);
  display.setCursor((128 - w) / 2, 45);
  display.print(dateStr);

  // Blinking indicator dot
  if ((millis() / 500) % 2 == 0) {
    display.fillCircle(64, 58, 2, SSD1306_WHITE);
  }

  // Bottom prompt text
  display.setTextSize(1);
  display.setCursor(25, 55);
  display.print("Tap your card");

  display.display();
}

void showReadingCard() {
  display.clearDisplay();

  // Rapid dual-LED blink (card detected)
  for (int i = 0; i < 2; i++) {
    digitalWrite(LED_GREEN, HIGH);
    digitalWrite(LED_RED, HIGH);
    delay(80);
    digitalWrite(LED_GREEN, LOW);
    digitalWrite(LED_RED, LOW);
    delay(80);
  }

  // Centered RFID icon
  drawRFIDIcon(54, 10);

  // Status text
  display.setTextSize(2);
  display.setCursor(22, 30);
  display.println("READING");

  // Loading bar with alternating LEDs
  for (int c = 0; c < 3; c++) {
    if (c % 2 == 0) {
      digitalWrite(LED_GREEN, HIGH);
    } else {
      digitalWrite(LED_RED, HIGH);
    }

    for (int i = 0; i < 8; i++) {
      int x = 44 + (i * 5);
      if (i <= c * 3) {
        display.fillRect(x, 50, 3, 8, SSD1306_WHITE);
      }
    }
    display.display();
    delay(150);

    digitalWrite(LED_GREEN, LOW);
    digitalWrite(LED_RED, LOW);
  }
}

void showProcessing() {
  display.clearDisplay();
  display.setTextSize(2);
  display.setCursor(4, 15);
  display.println("PROCESSING");

  // Animated dots with alternating LEDs
  for (int i = 0; i < 4; i++) {
    if (i % 2 == 0) {
      digitalWrite(LED_GREEN, HIGH);
      digitalWrite(LED_RED, LOW);
    } else {
      digitalWrite(LED_GREEN, LOW);
      digitalWrite(LED_RED, HIGH);
    }

    display.fillRect(30, 40, 70, 10, SSD1306_BLACK);
    display.setTextSize(2);
    display.setCursor(40, 40);
    for (int j = 0; j <= i; j++) {
      display.print(".");
    }
    display.display();
    tone(BUZZER, 1500 + (i * 100), 80);
    delay(350);
  }

  // Turn off LEDs
  digitalWrite(LED_GREEN, LOW);
  digitalWrite(LED_RED, LOW);
}

void showAccessGranted() {
  display.clearDisplay();

  // Large centered checkmark
  drawCheckmark(44, 5);

  // Status text
  display.setTextSize(2);
  display.setCursor(22, 35);
  display.println("GRANTED");

  // Double border frame
  display.drawRect(5, 5, 118, 54, SSD1306_WHITE);
  display.drawRect(6, 6, 116, 52, SSD1306_WHITE);

  display.display();

  // Pulsing green LED feedback
  for (int i = 0; i < 3; i++) {
    digitalWrite(LED_GREEN, HIGH);
    delay(200);
    digitalWrite(LED_GREEN, LOW);
    delay(100);
  }

  // Solid green LED for 800ms
  digitalWrite(LED_GREEN, HIGH);
  delay(800);
  digitalWrite(LED_GREEN, LOW);
}

void showAccessDenied() {
  display.clearDisplay();

  // Large centered X mark
  drawXMark(44, 5);

  // Status text
  display.setTextSize(2);
  display.setCursor(28, 35);
  display.println("DENIED");

  // Flashing frame + red LED effect
  for (int i = 0; i < 3; i++) {
    digitalWrite(LED_RED, HIGH);
    display.drawRect(5, 5, 118, 54, SSD1306_WHITE);
    display.drawRect(6, 6, 116, 52, SSD1306_WHITE);
    display.display();
    delay(180);

    digitalWrite(LED_RED, LOW);
    display.fillRect(5, 5, 118, 54, SSD1306_BLACK);
    display.setTextSize(2);
    display.setCursor(28, 35);
    display.println("DENIED");
    drawXMark(44, 5);
    display.display();
    delay(180);
  }

  // Solid red LED for 600ms
  digitalWrite(LED_RED, HIGH);
  display.drawRect(5, 5, 118, 54, SSD1306_WHITE);
  display.drawRect(6, 6, 116, 52, SSD1306_WHITE);
  display.display();
  delay(600);
  digitalWrite(LED_RED, LOW);
}

void showClockError() {
  display.clearDisplay();

  // Warning triangle icon
  display.fillTriangle(64, 10, 50, 35, 78, 35, SSD1306_WHITE);
  display.fillTriangle(64, 15, 55, 32, 73, 32, SSD1306_BLACK);
  display.fillCircle(64, 26, 2, SSD1306_WHITE);
  display.fillRect(62, 18, 4, 6, SSD1306_WHITE);

  display.setTextSize(1);
  display.setCursor(22, 42);
  display.println("CLOCK-IN ERROR");
  display.setCursor(37, 54);
  display.println("Try again");

  display.display();

  // Rapid alternating blink of both LEDs
  for (int i = 0; i < 5; i++) {
    digitalWrite(LED_RED, HIGH);
    digitalWrite(LED_GREEN, LOW);
    delay(120);
    digitalWrite(LED_RED, LOW);
    digitalWrite(LED_GREEN, HIGH);
    delay(120);
  }

  // Solid red LED for 700ms
  digitalWrite(LED_GREEN, LOW);
  digitalWrite(LED_RED, HIGH);
  delay(700);
  digitalWrite(LED_RED, LOW);
}

void showConnectingWiFi() {
  display.clearDisplay();

  // Animated WiFi connecting screen
  for (int i = 0; i < 10; i++) {
    display.fillRect(0, 0, 128, 64, SSD1306_BLACK);

    if (i % 2 == 0) {
      digitalWrite(LED_GREEN, HIGH);
      digitalWrite(LED_RED, LOW);
    } else {
      digitalWrite(LED_GREEN, LOW);
      digitalWrite(LED_RED, HIGH);
    }

    int offset = (i % 3) * 15;
    drawWiFiIcon(54 + offset - 15, 5, false);

    display.setTextSize(2);
    display.setCursor(4, 30);
    display.println("CONNECTING");

    // Progress bar
    int progress = (i * 12);
    display.drawRect(14, 50, 100, 8, SSD1306_WHITE);
    display.fillRect(16, 52, progress, 4, SSD1306_WHITE);

    display.display();

    tone(BUZZER, 2000 + (i * 50), 50);
    delay(200);
  }

  digitalWrite(LED_GREEN, LOW);
  digitalWrite(LED_RED, LOW);
}

void showWiFiConnected() {
  display.clearDisplay();

  // Large checkmark
  drawCheckmark(44, 5);

  display.setTextSize(2);
  display.setCursor(10, 32);
  display.println("CONNECTED");

  display.setTextSize(1);
  String ip = WiFi.localIP().toString();
  display.setCursor((128 - (ip.length() * 6)) / 2, 52);
  display.print(ip);

  display.display();

  // Green LED success blink
  for (int i = 0; i < 4; i++) {
    digitalWrite(LED_GREEN, HIGH);
    delay(150);
    digitalWrite(LED_GREEN, LOW);
    delay(150);
  }

  playWiFiConnectedSound();

  // Solid green LED for 1 second
  digitalWrite(LED_GREEN, HIGH);
  delay(1000);
  digitalWrite(LED_GREEN, LOW);
}

void showWiFiError() {
  display.clearDisplay();

  // Large X mark
  drawXMark(44, 5);

  display.setTextSize(2);
  display.setCursor(10, 32);
  display.println("NO SIGNAL");

  display.setTextSize(1);
  display.setCursor(25, 52);
  display.println("Restarting...");

  display.display();

  // Rapid red LED error blink
  for (int i = 0; i < 6; i++) {
    digitalWrite(LED_RED, HIGH);
    tone(BUZZER, 400 - (i * 30), 150);
    delay(200);
    digitalWrite(LED_RED, LOW);
    delay(200);
  }
}

// ==================== DRAWING HELPERS ====================

void drawWiFiIcon(int x, int y, bool connected) {
  if (connected) {
    display.fillCircle(x + 10, y + 7, 1, SSD1306_WHITE);
    display.drawCircle(x + 10, y + 7, 3, SSD1306_WHITE);
    display.drawCircle(x + 10, y + 7, 5, SSD1306_WHITE);
    display.drawCircle(x + 10, y + 7, 7, SSD1306_WHITE);
    display.fillRect(x + 10, y + 7, 1, 1, SSD1306_BLACK);
  } else {
    display.drawCircle(x + 10, y + 7, 3, SSD1306_WHITE);
    display.drawCircle(x + 10, y + 7, 5, SSD1306_WHITE);
    display.drawLine(x + 4, y + 1, x + 16, y + 13, SSD1306_WHITE);
  }
}

void drawRFIDIcon(int x, int y) {
  display.drawRect(x, y, 20, 7, SSD1306_WHITE);
  display.fillRect(x + 2, y + 2, 3, 3, SSD1306_WHITE);
  display.drawLine(x + 8, y + 2, x + 10, y + 2, SSD1306_WHITE);
  display.drawLine(x + 8, y + 4, x + 12, y + 4, SSD1306_WHITE);
  display.drawCircle(x + 15, y + 3, 2, SSD1306_WHITE);
}

void drawCheckmark(int x, int y) {
  // Thick checkmark
  display.drawLine(x, y + 15, x + 10, y + 25, SSD1306_WHITE);
  display.drawLine(x + 1, y + 15, x + 11, y + 25, SSD1306_WHITE);
  display.drawLine(x + 2, y + 15, x + 12, y + 25, SSD1306_WHITE);

  display.drawLine(x + 10, y + 25, x + 35, y, SSD1306_WHITE);
  display.drawLine(x + 11, y + 25, x + 36, y, SSD1306_WHITE);
  display.drawLine(x + 12, y + 25, x + 37, y, SSD1306_WHITE);
}

void drawXMark(int x, int y) {
  // Thick X mark
  display.drawLine(x, y, x + 35, y + 25, SSD1306_WHITE);
  display.drawLine(x + 1, y, x + 36, y + 25, SSD1306_WHITE);
  display.drawLine(x + 2, y, x + 37, y + 25, SSD1306_WHITE);

  display.drawLine(x + 35, y, x, y + 25, SSD1306_WHITE);
  display.drawLine(x + 36, y, x + 1, y + 25, SSD1306_WHITE);
  display.drawLine(x + 37, y, x + 2, y + 25, SSD1306_WHITE);
}

void loadingAnimation(int cycles) {
  for (int c = 0; c < cycles; c++) {
    for (int i = 0; i < 8; i++) {
      int x = 44 + (i * 5);
      if (i <= c * 3) {
        display.fillRect(x, 50, 3, 8, SSD1306_WHITE);
      }
    }
    display.display();
    delay(150);
  }
}

// ==================== ENHANCED BUZZER SOUND FUNCTIONS ====================

void playAcceptSound() {
  // Success melody (three ascending harmonious tones: C, E, G)
  int melody[] = {1047, 1319, 1568};
  for (int i = 0; i < 3; i++) {
    tone(BUZZER, melody[i], 150);
    delay(180);
  }
  noTone(BUZZER);
}

void playDeniedSound() {
  // Error sound (two descending tones)
  tone(BUZZER, 800, 250);
  delay(300);
  tone(BUZZER, 400, 400);
  delay(450);
  noTone(BUZZER);
}

void playErrorSound() {
  // Pulsing alert sound
  for (int i = 0; i < 3; i++) {
    tone(BUZZER, 300, 200);
    delay(250);
  }
  noTone(BUZZER);
}

void playWiFiConnectedSound() {
  // Successful connection chime
  tone(BUZZER, 1000, 100);
  delay(120);
  tone(BUZZER, 1500, 100);
  delay(120);
  tone(BUZZER, 2000, 200);
  delay(220);
  noTone(BUZZER);
}

void playIdleBeep() {
  // Very subtle "system active" chirp
  tone(BUZZER, 3000, 30);
  delay(50);
  noTone(BUZZER);
}

// ==================== TELEGRAM FUNCTIONS ====================

bool notifyTelegram(String uid, String type, String employeeName) {
  HTTPClient http;
  String url = "http://" + String(serverIP) + ":" + String(serverPort) + "/api/telegramnotifications/clock-event";

  Serial.println("SENDING DIRECT TELEGRAM NOTIFICATION");

  http.begin(url);
  http.addHeader("Content-Type", "application/json");
  http.addHeader("User-Agent", "ESP32-RFID-Reader");
  http.setTimeout(15000);

  String localIp = WiFi.localIP().toString();
  String json = "";

  if (employeeName != "") {
    json = "{\"rfidCode\":\"" + uid + "\",\"ip\":\"" + localIp + "\",\"type\":\"" + type + "\",\"employeeName\":\"" + employeeName + "\"}";
  } else {
    json = "{\"rfidCode\":\"" + uid + "\",\"ip\":\"" + localIp + "\",\"type\":\"" + type + "\"}";
  }

  int httpCode = http.POST(json);
  http.end();
  return (httpCode == 200);
}

bool testTelegramConnection() {
  HTTPClient http;
  String url = "http://" + String(serverIP) + ":" + String(serverPort) + "/api/telegramnotifications/test";

  http.begin(url);
  http.addHeader("Content-Type", "application/json");
  http.addHeader("User-Agent", "ESP32-RFID-Reader");
  http.setTimeout(10000);

  String localIp = WiFi.localIP().toString();
  String json = "{\"message\":\"Test from physical ESP32\",\"ip\":\"" + localIp + "\"}";

  int httpCode = http.POST(json);
  http.end();
  return (httpCode == 200);
}

// ==================== RFID FUNCTIONS ====================

String readUID() {
  String uid = "";
  for (byte i = 0; i < mfrc522.uid.size; i++) {
    uid += String(mfrc522.uid.uidByte[i] < 0x10 ? "0" : "");
    uid += String(mfrc522.uid.uidByte[i], HEX);
  }
  uid.toUpperCase();
  return uid;
}

void processCard(String uid) {
  // Visual and audible card detection feedback
  for (int i = 0; i < 2; i++) {
    digitalWrite(LED_GREEN, HIGH);
    digitalWrite(LED_RED, HIGH);
    tone(BUZZER, 2500, 100);
    delay(120);
    digitalWrite(LED_GREEN, LOW);
    digitalWrite(LED_RED, LOW);
    delay(120);
  }

  bool validCard = verifyCard(uid);

  if (validCard) {
    Serial.println("Valid card, recording attendance...");
    showProcessing();

    if (recordAttendance(uid)) {
      Serial.println("Attendance recorded successfully!");
      notifyTelegram(uid, "VALID", "Verified Employee");

      showAccessGranted();
      playAcceptSound();

      delay(1200);
    } else {
      Serial.println("Failed to record attendance");
      notifyTelegram(uid, "ERROR", "");

      showClockError();
      playErrorSound();

      delay(1500);
    }
  } else {
    Serial.println("Invalid or unregistered card");
    notifyTelegram(uid, "INVALID", "");

    showAccessDenied();
    playDeniedSound();
    sendToCapture(uid);

    delay(1200);
  }
}

void sendToCapture(String uid) {
  HTTPClient http;
  String url = "http://" + String(serverIP) + ":" + String(serverPort) + "/api/rfid/capture/unknown";

  http.begin(url);
  http.addHeader("Content-Type", "application/json");
  http.addHeader("User-Agent", "ESP32-RFID-Reader");
  http.setTimeout(8000);

  String json = "{\"rfidCode\":\"" + uid + "\"}";
  http.POST(json);
  http.end();
}

bool verifyCard(String uid) {
  HTTPClient http;
  String url = "http://" + String(serverIP) + ":" + String(serverPort) + "/api/rfid/verify/" + uid;

  http.begin(url);
  http.addHeader("User-Agent", "ESP32-RFID-Reader");
  http.setTimeout(10000);

  int httpCode = http.GET();

  if (httpCode == 200) {
    String response = http.getString();

    if (response.indexOf("\"valid\":true") >= 0) {
      http.end();
      return true;
    } else if (response.indexOf("\"valid\":false") >= 0) {
      http.end();
      return false;
    }

    DynamicJsonDocument doc(1024);
    DeserializationError error = deserializeJson(doc, response);

    if (!error && doc.containsKey("valid")) {
      bool valid = doc["valid"];
      http.end();
      return valid;
    }
  }

  http.end();
  return false;
}

bool recordAttendance(String uid) {
  HTTPClient http;
  String url = "http://" + String(serverIP) + ":" + String(serverPort) + "/api/attendance/rfid";

  http.begin(url);
  http.addHeader("Content-Type", "application/json");
  http.addHeader("User-Agent", "ESP32-RFID-Reader");
  http.setTimeout(10000);

  String localIp = WiFi.localIP().toString();
  String json = "{\"rfidCode\":\"" + uid + "\",\"ip\":\"" + localIp + "\"}";

  int httpCode = http.POST(json);
  http.end();

  return (httpCode == 200);
}

// ==================== WIFI FUNCTIONS ====================

void connectWiFi() {
  showConnectingWiFi();

  Serial.println("Connecting to WiFi...");
  WiFi.begin(ssid, password);

  int attempts = 0;
  while (WiFi.status() != WL_CONNECTED && attempts < 30) {
    delay(500);
    attempts++;
  }

  if (WiFi.status() == WL_CONNECTED) {
    Serial.println("WiFi connected!");
    Serial.print("IP: ");
    Serial.println(WiFi.localIP());
    showWiFiConnected();
  } else {
    Serial.println("WiFi connection failed!");
    showWiFiError();
  }
}
```

## System Usage

**Sign In:** Navigate to `/login.html`.

* Default credentials: Create an initial user directly in the database or via the user management endpoint if enabled.

**Dashboard:** View general attendance statistics in real time.

**RFID Management:**

* Go to `Management > RFID Cards`.

* Enable **Capture Mode** from the web dashboard.

* Tap a new card on the ESP32 reader.

* Assign the captured card to an existing employee.

## API & Documentation

The project includes Swagger to document and test all endpoints. Once the application is running, navigate to:

```plaintext
https://localhost:7071/swagger
```

## License & Author

This project is owned by **NokyTech Team**.

Distributed under the **GNU General Public License v3.0**.
See the `LICENSE` file for full details.
