#include <NimBLEDevice.h>
#include <sstream>

// --- PIN TANIMLAMALARI ---
const int kanallar[] = {14, 26, 25, 27};
const int kanalSayisi = 4;

// --- UUID TANIMLAMALARI ---
#define SERVICE_UUID        "4fafc201-1fb5-459e-8fcc-c5c9c331914b"
#define CHARACTERISTIC_UUID "beb5483e-36e1-4688-b7f5-ea07361b26a8"

struct KanalGorev {
    int pin;
    int sure;
};

// --- BAĞIMSIZ PÜSKÜRTME GÖREVİ ---
void puskurtmeGorevi(void *pvParameters) {
    KanalGorev *data = (KanalGorev *)pvParameters;
    int p = data->pin;
    int s = data->sure;
    delete data;

    digitalWrite(p, HIGH);
    vTaskDelay(pdMS_TO_TICKS(s));
    digitalWrite(p, LOW);

    Serial.printf("[SISTEM] Pin %d kapandi.\n", p);
    vTaskDelete(NULL);
}

// --- BAĞLANTI DURUM TAKİBİ (Yeni sürüm parametreleri eklendi) ---
class MyServerCallbacks: public NimBLEServerCallbacks {
    void onConnect(NimBLEServer* pServer, NimBLEConnInfo& connInfo) {
        Serial.println(">>> TELEFON BAGLANDI!");
    };
    void onDisconnect(NimBLEServer* pServer, NimBLEConnInfo& connInfo, int reason) {
        Serial.println("<<< TELEFON KOPTU! Reklam yeniden basliyor...");
        NimBLEDevice::getAdvertising()->start();
    }
};

// --- VERİ ALMA (Yeni sürüm parametreleri eklendi) ---
class MyCallbacks : public NimBLECharacteristicCallbacks {
    void onWrite(NimBLECharacteristic* pCharacteristic, NimBLEConnInfo& connInfo) {
        std::string value = pCharacteristic->getValue();
        
        if (value.length() > 0) {
            Serial.printf("--- GELEN KOMUT: %s ---\n", value.c_str());

            std::stringstream ss(value);
            std::string segment;
            int i = 0;

            while (std::getline(ss, segment, ',') && i < kanalSayisi) {
                int sureMs = atoi(segment.c_str());

                if (sureMs > 0) {
                    KanalGorev *yeniGorev = new KanalGorev;
                    yeniGorev->pin = kanallar[i];
                    yeniGorev->sure = sureMs;
                    xTaskCreate(puskurtmeGorevi, "KanalTask", 2048, (void *)yeniGorev, 1, NULL);
                    Serial.printf("[BILGI] Kanal %d tetiklendi: %d ms\n", i, sureMs);
                }
                i++;
            }
        }
    }
};

void setup() {
    Serial.begin(115200);
    delay(1000);
    Serial.println("\nAKILLI KOKU SISTEMI BASLATILIYOR (v2.3.7)...");

    for (int i = 0; i < kanalSayisi; i++) {
        pinMode(kanallar[i], OUTPUT);
        digitalWrite(kanallar[i], LOW);
    }

    NimBLEDevice::init("KOKU_SISTEMI_ESP32");
    NimBLEServer* pServer = NimBLEDevice::createServer();
    pServer->setCallbacks(new MyServerCallbacks());

    NimBLEService* pService = pServer->createService(SERVICE_UUID);
    NimBLECharacteristic* pCharacteristic = pService->createCharacteristic(
                                                CHARACTERISTIC_UUID,
                                                NIMBLE_PROPERTY::WRITE | 
                                                NIMBLE_PROPERTY::WRITE_NR
                                            );

    pCharacteristic->setCallbacks(new MyCallbacks());
    pService->start();

    NimBLEAdvertising* pAdvertising = NimBLEDevice::getAdvertising();
    pAdvertising->addServiceUUID(SERVICE_UUID);
    // Hata veren satırı düzelttik:
    pAdvertising->enableScanResponse(true); 
    pAdvertising->start();

    Serial.println("DURUM: Beklemede... Telefondan baglanin.");
}

void loop() {
    vTaskDelay(pdMS_TO_TICKS(1000));
}