using System;
using System.Drawing;
using System.Windows.Forms;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace KokuSistemi_CS
{
    public partial class Form1 : Form
    {
        // Bluetooth deðiþkenleri
        private BluetoothLEDevice? bleDevice = null;
        private GattCharacteristic? kokuChar = null;

        // ESP32'deki UUID'ler (Kesin doðru olmalý)
        private readonly Guid SERVICE_UUID = Guid.Parse("4fafc201-1fb5-459e-8fcc-c5c9c331914b");
        private readonly Guid CHAR_UUID = Guid.Parse("beb5483e-36e1-4688-b7f5-ea07361b26a8");

        // Form elementleri
        private TextBox[] txtKanallar = new TextBox[4];
        private Button btnBaglan = new Button();
        private Button btnGonder = new Button();
        private Label lblDurum = new Label();

        public Form1()
        {
            InitializeComponentCustom();
            CheckForIllegalCrossThreadCalls = false;
        }

        private void InitializeComponentCustom()
        {
            this.Text = "Akýllý Koku Kontrol Paneli";
            this.Size = new Size(420, 350);
            this.StartPosition = FormStartPosition.CenterScreen;

            btnBaglan.Text = "CÝHAZI BUL VE BAÐLAN";
            btnBaglan.Location = new Point(20, 20);
            btnBaglan.Size = new Size(360, 45);
            btnBaglan.BackColor = Color.LightSteelBlue;
            btnBaglan.Click += btnBaglan_Click;

            for (int i = 0; i < 4; i++)
            {
                Label lbl = new Label() { Text = $"Kanal {i + 1} (ms):", Location = new Point(20, 85 + (i * 35)), Width = 100 };
                txtKanallar[i] = new TextBox() { Text = "0", Location = new Point(130, 82 + (i * 35)), Width = 250 };
                this.Controls.Add(lbl);
                this.Controls.Add(txtKanallar[i]);
            }

            btnGonder.Text = "KOMUTU GÖNDER";
            btnGonder.Location = new Point(20, 235);
            btnGonder.Size = new Size(360, 45);
            btnGonder.BackColor = Color.LightGray;
            btnGonder.Click += btnGonder_Click;

            lblDurum.Text = "Durum: Hazýr";
            lblDurum.Dock = DockStyle.Bottom;
            this.Controls.Add(btnBaglan);
            this.Controls.Add(btnGonder);
            this.Controls.Add(lblDurum);
        }

        private async void btnBaglan_Click(object? sender, EventArgs e)
        {
            try
            {
                lblDurum.Text = "Cihaz aranýyor...";
                btnBaglan.Enabled = false;

                // 1. ADIM: Tüm Bluetooth cihazlarýný tara
                string selector = BluetoothLEDevice.GetDeviceSelector();
                var devices = await DeviceInformation.FindAllAsync(selector);

                DeviceInformation? selectedDevice = null;
                foreach (var device in devices)
                {
                    // ESP32'yi isminden taný
                    if (device.Name.Contains("KOKU") || device.Name.Contains("ESP32"))
                    {
                        selectedDevice = device;
                        break;
                    }
                }

                if (selectedDevice == null)
                {
                    lblDurum.Text = "ESP32 Bulunamadý! (Telefonda Bluetooth açýk mý?)";
                    btnBaglan.Enabled = true;
                    return;
                }

                // 2. ADIM: Baðlantý (Standart Mod - Uncached YOK)
                bleDevice = await BluetoothLEDevice.FromIdAsync(selectedDevice.Id);

                var gattServices = await bleDevice.GetGattServicesForUuidAsync(SERVICE_UUID); // Basit baðlantý

                if (gattServices.Status == GattCommunicationStatus.Success)
                {
                    var characteristics = await gattServices.Services[0].GetCharacteristicsForUuidAsync(CHAR_UUID);

                    if (characteristics.Status == GattCommunicationStatus.Success)
                    {
                        kokuChar = characteristics.Characteristics[0];
                        lblDurum.Text = "BAÐLANDI: " + selectedDevice.Name;
                        btnBaglan.BackColor = Color.LimeGreen;
                        btnBaglan.Text = "BAÐLANTI AKTÝF";
                    }
                    else
                    {
                        lblDurum.Text = "Hata: Karakteristik okunamadý.";
                        btnBaglan.Enabled = true;
                    }
                }
                else
                {
                    // Eðer burada hata veriyorsa cihazý Windows ayarlarýndan silip tekrar denemek gerekir.
                    lblDurum.Text = "Hata: Servis bulunamadý (Eþleþmeyi kaldýrýp deneyin)";
                    btnBaglan.Enabled = true;
                }
            }
            catch (Exception ex)
            {
                lblDurum.Text = "Kritik Hata: " + ex.Message;
                btnBaglan.Enabled = true;
            }
        }

        private async void btnGonder_Click(object? sender, EventArgs e)
        {
            if (kokuChar == null)
            {
                lblDurum.Text = "Önce baðlanmalýsýnýz!";
                return;
            }

            try
            {
                string komut = $"{txtKanallar[0].Text},{txtKanallar[1].Text},{txtKanallar[2].Text},{txtKanallar[3].Text}";

                var writer = new DataWriter();
                writer.WriteString(komut);

                // --- HAYAT KURTARAN SATIR BURASI ---
                // Windows'a "Cevap bekleme, sadece gönder" diyoruz.
                var result = await kokuChar.WriteValueAsync(writer.DetachBuffer(), GattWriteOption.WriteWithoutResponse);
                // -----------------------------------

                if (result == GattCommunicationStatus.Success)
                {
                    lblDurum.Text = "Baþarýyla Gönderildi: " + komut;
                }
                else
                {
                    lblDurum.Text = "Gönderim Baþarýsýz: " + result.ToString();
                }
            }
            catch (Exception ex)
            {
                lblDurum.Text = "Baðlantý Koptu: " + ex.Message;
                // Baðlantý koparsa butonlarý sýfýrla
                kokuChar = null;
                btnBaglan.Enabled = true;
                btnBaglan.Text = "TEKRAR BAÐLAN";
                btnBaglan.BackColor = Color.LightSteelBlue;
            }
        }
    }
}