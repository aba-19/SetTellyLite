using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualBasic;

namespace WindowsFormsApp1
{
    public partial class Form1 : Form
    {
        #region cmd dll
        private Process cmdProcess;

        // Импорт WinAPI функций
        [DllImport("user32.dll")]
        static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("user32.dll")]
        static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int GWL_STYLE = -16;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const int SW_SHOWMAXIMIZED = 3;
        private const int SW_SHOWNORMAL = 1;

        public string tracecmd;
        #endregion

        // Сохраненная конфигурация для восстановления
        private NetworkInfo savedNetworkConfig;

        public Form1()
        {
            InitializeComponent();
            panel4.Visible = false;

            // Проверяем, есть ли изображение в pictureBox1
            if (pictureBox1.Image != null)
            {
                pictureBox1.Image.RotateFlip(RotateFlipType.Rotate180FlipY);
            }

            UpdateNetworkDisplay();
            CheckAdministratorRights();
        }

        // Проверка прав администратора при запуске
        private void CheckAdministratorRights()
        {
            if (!IsAdministrator())
            {
                MessageBox.Show("Внимание! Программа запущена без прав администратора.\n\n" +
                               "Для изменения сетевых настроек необходимы права администратора.\n" +
                               "Некоторые функции могут работать некорректно.",
                    "Предупреждение", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // Метод для обновления отображения сетевой информации
        private void UpdateNetworkDisplay()
        {
            try
            {
                var networkInfo = NetworkHelper.GetLocalIPv4Info();
                if (networkInfo != null && networkInfo.IPAddress != null)
                {
                    labelip1.Text = $"IP: {networkInfo.IPAddress}";
                    labelmask1.Text = $"Маска: {networkInfo.SubnetMask}";
                    labelgate1.Text = $"Шлюз: {networkInfo.Gateway}";
                    labeldns1.Text = $"DNS: {string.Join(", ", networkInfo.DNSServers)}";
                }
                else
                {
                    labelip1.Text = "IP: Не определен";
                    labelmask1.Text = "Маска: Не определена";
                    labelgate1.Text = "Шлюз: Не определен";
                    labeldns1.Text = "DNS: Не определены";
                }
            }
            catch (Exception ex)
            {
                labelip1.Text = "IP: Ошибка получения";
                Debug.WriteLine($"Ошибка UpdateNetworkDisplay: {ex.Message}");
            }
        }

        // Сохранение первоначальной конфигурации
        private void buttonSave_Click(object sender, EventArgs e)
        {
            try
            {
                savedNetworkConfig = NetworkHelper.GetLocalIPv4Info();

                if (savedNetworkConfig != null && savedNetworkConfig.IPAddress != null)
                {
                    SaveConfigToFile(savedNetworkConfig);
                    MessageBox.Show($"Конфигурация сохранена:\n{savedNetworkConfig}",
                        "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    buttonBackup.Enabled = true;
                }
                else
                {
                    MessageBox.Show("Не удалось получить текущую конфигурацию сети!",
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении конфигурации: {ex.Message}",
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Восстановление сохраненной конфигурации
        private void buttonBackup_Click(object sender, EventArgs e)
        {
            try
            {
                if (!IsAdministrator())
                {
                    MessageBox.Show("Для восстановления настроек необходимы права администратора!",
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                NetworkInfo configToRestore = null;

                // Пытаемся загрузить из памяти
                if (savedNetworkConfig != null)
                {
                    configToRestore = savedNetworkConfig;
                }
                else
                {
                    // Пытаемся загрузить из файла
                    configToRestore = LoadConfigFromFile();
                }

                if (configToRestore == null || configToRestore.IPAddress == null)
                {
                    MessageBox.Show("Нет сохраненной конфигурации для восстановления!\n" +
                                   "Сначала сохраните конфигурацию кнопкой 'Сохранить'.",
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Применяем сохраненную конфигурацию
                bool success = SetNetworkConfiguration(
                    configToRestore.IPAddress,
                    configToRestore.SubnetMask,
                    configToRestore.Gateway != "Не указан" ? configToRestore.Gateway : "",
                    configToRestore.DNSServers?.FirstOrDefault(d => d != "Не указаны") ?? "",
                    configToRestore.DNSServers?.Skip(1).FirstOrDefault(d => d != "Не указаны") ?? ""
                );

                if (success)
                {
                    MessageBox.Show($"Конфигурация восстановлена:\n{configToRestore}",
                        "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    // Ждем применения настроек
                    Thread.Sleep(2000);
                    UpdateNetworkDisplay();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при восстановлении конфигурации: {ex.Message}",
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Применение конфигурации из MaskedTextBox
        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                // Проверяем права администратора
                if (!IsAdministrator())
                {
                    MessageBox.Show("Для изменения сетевых настроек необходимы права администратора!\n" +
                                   "Перезапустите программу от имени администратора.",
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string ipAddress = maskIP.Text.Trim();
                string subnetMask = maskSubnet.Text.Trim();
                string gateway = maskGateway.Text.Trim();
                string dns1 = maskDNS1.Text.Trim();
                string dns2 = maskDNS2?.Text.Trim() ?? "";

                // Проверяем IP и маску
                if (string.IsNullOrWhiteSpace(ipAddress))
                {
                    MessageBox.Show("Введите IP адрес!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (string.IsNullOrWhiteSpace(subnetMask))
                {
                    MessageBox.Show("Введите маску подсети!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Валидация IP адреса
                if (!ValidateIPAddress(ipAddress))
                {
                    MessageBox.Show("Введите корректный IP адрес (например, 192.168.1.100)!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Валидация маски подсети
                if (!ValidateSubnetMask(subnetMask))
                {
                    MessageBox.Show("Введите корректную маску подсети (например, 255.255.255.0)!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Валидация шлюза (если указан)
                if (!string.IsNullOrWhiteSpace(gateway) && !ValidateIPAddress(gateway))
                {
                    MessageBox.Show("Введите корректный IP адрес шлюза!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Валидация DNS (если указаны)
                if (!string.IsNullOrWhiteSpace(dns1) && !ValidateIPAddress(dns1))
                {
                    MessageBox.Show("Введите корректный IP адрес DNS сервера!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(dns2) && !ValidateIPAddress(dns2))
                {
                    MessageBox.Show("Введите корректный IP адрес DNS сервера!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Применяем настройки
                bool success = SetNetworkConfiguration(ipAddress, subnetMask, gateway, dns1, dns2);

                if (success)
                {
                    MessageBox.Show("Сетевые настройки успешно применены!", "Успех",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);

                    // Ждем применения настроек
                    Thread.Sleep(2000);
                    UpdateNetworkDisplay();
                    panel4.Visible = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Метод для установки сетевых настроек
        private bool SetNetworkConfiguration(string ipAddress, string subnetMask, string gateway, string dns1, string dns2)
        {
            try
            {
                // Получаем все сетевые интерфейсы
                var networkInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(nic => nic.OperationalStatus == OperationalStatus.Up &&
                          (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                           nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211))
                    .ToList();

                if (!networkInterfaces.Any())
                {
                    MessageBox.Show("Не найден активный сетевой интерфейс!", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                bool success = false;
                string selectedInterface = "";

                using (ManagementClass managementClass = new ManagementClass("Win32_NetworkAdapterConfiguration"))
                {
                    foreach (ManagementObject mo in managementClass.GetInstances())
                    {
                        bool ipEnabled = false;
                        string description = "";

                        try
                        {
                            ipEnabled = (bool)mo["IPEnabled"];
                            description = mo["Description"]?.ToString() ?? "";
                        }
                        catch { continue; }

                        if (ipEnabled && networkInterfaces.Any(nic => description.Contains(nic.Name) || nic.Description.Contains(description)))
                        {
                            selectedInterface = description;

                            try
                            {
                                // Устанавливаем новые IP и маску
                                ManagementBaseObject newIP = mo.GetMethodParameters("EnableStatic");
                                newIP["IPAddress"] = new string[] { ipAddress };
                                newIP["SubnetMask"] = new string[] { subnetMask };
                                mo.InvokeMethod("EnableStatic", newIP, null);

                                // Небольшая задержка между операциями
                                Thread.Sleep(500);

                                // Устанавливаем шлюз (если указан)
                                if (!string.IsNullOrWhiteSpace(gateway))
                                {
                                    ManagementBaseObject newGateway = mo.GetMethodParameters("SetGateways");
                                    newGateway["DefaultIPGateway"] = new string[] { gateway };
                                    newGateway["GatewayCostMetric"] = new int[] { 1 };
                                    mo.InvokeMethod("SetGateways", newGateway, null);
                                    Thread.Sleep(500);
                                }

                                // Устанавливаем DNS серверы (если указаны)
                                List<string> dnsList = new List<string>();
                                if (!string.IsNullOrWhiteSpace(dns1))
                                    dnsList.Add(dns1);
                                if (!string.IsNullOrWhiteSpace(dns2))
                                    dnsList.Add(dns2);

                                if (dnsList.Any())
                                {
                                    ManagementBaseObject newDNS = mo.GetMethodParameters("SetDNSServerSearchOrder");
                                    newDNS["DNSServerSearchOrder"] = dnsList.ToArray();
                                    mo.InvokeMethod("SetDNSServerSearchOrder", newDNS, null);
                                }

                                success = true;
                                break;
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine($"Ошибка при настройке интерфейса {description}: {ex.Message}");
                            }
                        }
                    }
                }

                if (success)
                {
                    Debug.WriteLine($"Настройки применены для интерфейса: {selectedInterface}");
                }
                else
                {
                    MessageBox.Show("Не удалось применить настройки. Возможно, интерфейс не поддерживает изменение параметров.",
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }

                return success;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при установке настроек: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        // Проверка прав администратора
        private bool IsAdministrator()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    System.Security.Principal.WindowsPrincipal principal = new System.Security.Principal.WindowsPrincipal(identity);
                    return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        // Валидация IP адреса
        private bool ValidateIPAddress(string ipAddress)
        {
            if (string.IsNullOrWhiteSpace(ipAddress))
                return false;

            IPAddress address;
            return IPAddress.TryParse(ipAddress, out address) && address.AddressFamily == AddressFamily.InterNetwork;
        }

        // Валидация маски подсети
        private bool ValidateSubnetMask(string subnetMask)
        {
            if (string.IsNullOrWhiteSpace(subnetMask))
                return false;

            IPAddress mask;
            if (!IPAddress.TryParse(subnetMask, out mask))
                return false;

            byte[] maskBytes = mask.GetAddressBytes();
            bool seenZero = false;

            foreach (byte b in maskBytes)
            {
                for (int i = 7; i >= 0; i--)
                {
                    bool bit = ((b >> i) & 1) == 1;
                    if (seenZero && bit)
                        return false;
                    if (!bit)
                        seenZero = true;
                }
            }
            return true;
        }

        // Переход на сайт
        private void buttonGoWeb_Click(object sender, EventArgs e)
        {
            try
            {
                string url = "http://192.168.222.222";

                // Проверяем текущий IP перед переходом
                var currentConfig = NetworkHelper.GetLocalIPv4Info();
                if (currentConfig != null && currentConfig.IPAddress != null)
                {
                    if (!IsIPInSameSubnet(currentConfig.IPAddress, "192.168.222.222", "255.255.255.0"))
                    {
                        DialogResult result = MessageBox.Show(
                            $"Текущий IP ({currentConfig.IPAddress}) не в подсети 192.168.222.x\n\n" +
                            $"Продолжить открытие {url}?",
                            "Предупреждение",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);

                        if (result != DialogResult.Yes)
                            return;
                    }
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось открыть браузер: {ex.Message}",
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Проверка принадлежности IP к подсети
        private bool IsIPInSameSubnet(string ip1, string ip2, string subnetMask)
        {
            try
            {
                IPAddress address1 = IPAddress.Parse(ip1);
                IPAddress address2 = IPAddress.Parse(ip2);
                IPAddress mask = IPAddress.Parse(subnetMask);

                byte[] ip1Bytes = address1.GetAddressBytes();
                byte[] ip2Bytes = address2.GetAddressBytes();
                byte[] maskBytes = mask.GetAddressBytes();

                for (int i = 0; i < maskBytes.Length; i++)
                {
                    if ((ip1Bytes[i] & maskBytes[i]) != (ip2Bytes[i] & maskBytes[i]))
                        return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        // Сохранение конфигурации в файл
        private void SaveConfigToFile(NetworkInfo config)
        {
            try
            {
                string appPath = Application.StartupPath;
                string configFile = Path.Combine(appPath, "network_backup.dat");

                using (StreamWriter writer = new StreamWriter(configFile))
                {
                    writer.WriteLine($"IP:{config.IPAddress}");
                    writer.WriteLine($"Mask:{config.SubnetMask}");
                    writer.WriteLine($"Gateway:{config.Gateway}");
                    writer.WriteLine($"DNS:{string.Join(";", config.DNSServers)}");
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Ошибка сохранения в файл: {ex.Message}");
            }
        }

        // Загрузка конфигурации из файла
        private NetworkInfo LoadConfigFromFile()
        {
            try
            {
                string appPath = Application.StartupPath;
                string configFile = Path.Combine(appPath, "network_backup.dat");

                if (!File.Exists(configFile))
                    return null;

                NetworkInfo config = new NetworkInfo();
                string[] lines = File.ReadAllLines(configFile);

                foreach (string line in lines)
                {
                    if (line.StartsWith("IP:"))
                        config.IPAddress = line.Substring(3);
                    else if (line.StartsWith("Mask:"))
                        config.SubnetMask = line.Substring(5);
                    else if (line.StartsWith("Gateway:"))
                        config.Gateway = line.Substring(8);
                    else if (line.StartsWith("DNS:"))
                    {
                        string dnsStr = line.Substring(4);
                        config.DNSServers = dnsStr.Split(';').ToList();
                    }
                }

                if (string.IsNullOrWhiteSpace(config.IPAddress))
                    return null;

                return config;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void panel3_Paint(object sender, PaintEventArgs e)
        {

        }

        private void buttonWebPointing_Click(object sender, EventArgs e)
        {
            try
            {
                string url = "http://192.168.222.222/ss54";

                // Проверяем текущий IP перед переходом
                var currentConfig = NetworkHelper.GetLocalIPv4Info();
                if (currentConfig != null && currentConfig.IPAddress != null)
                {
                    if (!IsIPInSameSubnet(currentConfig.IPAddress, "192.168.222.222", "255.255.255.0"))
                    {
                        DialogResult result = MessageBox.Show(
                            $"Текущий IP ({currentConfig.IPAddress}) не в подсети 192.168.222.x\n\n" +
                            $"Продолжить открытие {url}?",
                            "Предупреждение",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);

                        if (result != DialogResult.Yes)
                            return;
                    }
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось открыть браузер: {ex.Message}",
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public bool panelCmdOptions = false;

        private void button2_Click(object sender, EventArgs e)
        {
            EmbedConsoleInPanel();
        }

        // Метод отправки команд через буфер обмена
        private void ExecuteConsoleCommand(string command)
        {
            try
            {
                if (cmdProcess == null || cmdProcess.HasExited)
                {
                    MessageBox.Show("Консоль не запущена! Нажмите 'Запустить консоль' сначала.",
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Сохраняем текущее содержимое буфера обмена
                IDataObject oldData = Clipboard.GetDataObject();

                // Копируем команду в буфер обмена
                Clipboard.SetText(command);

                // Небольшая задержка перед вставкой
                Thread.Sleep(50);

                // Делаем окно консоли активным
                SetForegroundWindow(cmdProcess.MainWindowHandle);
                Thread.Sleep(100);

                // Отправляем Ctrl+V (вставка)
                keybd_event(0x11, 0, 0, UIntPtr.Zero); // Ctrl нажат
                Thread.Sleep(10);
                keybd_event(0x56, 0, 0, UIntPtr.Zero); // V нажата
                Thread.Sleep(20);
                keybd_event(0x56, 0, 0x0002, UIntPtr.Zero); // V отпущена
                Thread.Sleep(10);
                keybd_event(0x11, 0, 0x0002, UIntPtr.Zero); // Ctrl отпущен
                Thread.Sleep(100);

                // Отправляем Enter для выполнения команды
                keybd_event(0x0D, 0, 0, UIntPtr.Zero);
                Thread.Sleep(20);
                keybd_event(0x0D, 0, 0x0002, UIntPtr.Zero);

                // Восстанавливаем буфер обмена
                if (oldData != null)
                    Clipboard.SetDataObject(oldData, true);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка отправки команды: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Метод внедрения консоли
        private void EmbedConsoleInPanel()
        {
            try
            {
                // Закрываем старый процесс если есть
                if (cmdProcess != null && !cmdProcess.HasExited)
                {
                    cmdProcess.Kill();
                    cmdProcess.Dispose();
                    Thread.Sleep(500);
                }

                // Запускаем cmd процесс
                cmdProcess = new Process();
                cmdProcess.StartInfo.FileName = "cmd.exe";
                cmdProcess.StartInfo.UseShellExecute = true;
                cmdProcess.StartInfo.CreateNoWindow = false;
                cmdProcess.StartInfo.WindowStyle = ProcessWindowStyle.Normal;

                cmdProcess.Start();

                // Даем время на запуск процесса
                Thread.Sleep(1000);

                // Получаем handle окна cmd с повторами в случае неудачи
                IntPtr cmdHandle = IntPtr.Zero;
                int attempts = 0;

                while (cmdHandle == IntPtr.Zero && attempts < 15)
                {
                    // Проверяем, не завершился ли процесс
                    if (cmdProcess.HasExited)
                    {
                        MessageBox.Show("Процесс cmd.exe не запустился!", "Ошибка",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    try
                    {
                        // Пытаемся получить MainWindowHandle
                        cmdProcess.Refresh();
                        cmdHandle = cmdProcess.MainWindowHandle;

                        if (cmdHandle == IntPtr.Zero)
                        {
                            Thread.Sleep(300);
                            attempts++;
                        }
                    }
                    catch
                    {
                        Thread.Sleep(300);
                        attempts++;
                    }
                }

                if (cmdHandle == IntPtr.Zero)
                {
                    MessageBox.Show("Не удалось получить дескриптор окна cmd.exe!\n" +
                                  "Возможно, окно еще не создано.", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                // Внедряем окно cmd в нашу панель
                SetParent(cmdHandle, panelcmd.Handle);

                // Убираем рамку окна (чтобы выглядело как встроенное)
                int style = GetWindowLong(cmdHandle, GWL_STYLE);
                SetWindowLong(cmdHandle, GWL_STYLE, style & ~WS_CAPTION & ~WS_THICKFRAME);

                // Растягиваем на всю панель
                MoveWindow(cmdHandle, 0, 0, panelcmd.Width, panelcmd.Height, true);

                // Показываем окно
                ShowWindowAsync(cmdHandle, SW_SHOWMAXIMIZED);

                // Дополнительно принудительно перерисовываем панель
                panelcmd.Refresh();

                MessageBox.Show("Консоль успешно внедрена!", "Успех",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при внедрении консоли: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Form1_Resize(object sender, EventArgs e)
        {
            // При изменении размера формы подгоняем размер cmd под панель
            if (cmdProcess != null && !cmdProcess.HasExited && cmdProcess.MainWindowHandle != IntPtr.Zero)
            {
                MoveWindow(cmdProcess.MainWindowHandle, 0, 0, panelcmd.Width, panelcmd.Height, true);
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Закрываем cmd процесс при закрытии формы
            if (cmdProcess != null && !cmdProcess.HasExited)
            {
                cmdProcess.Kill();
                cmdProcess.Dispose();
            }
        }

        private void buttonTest_Click(object sender, EventArgs e)
        {
            ExecuteConsoleCommand("ipconfig /all");
        }

        private void button3_Click(object sender, EventArgs e)
        {
            ExecuteConsoleCommand("ping 192.168.222.222");
        }

        private void button4_Click(object sender, EventArgs e)
        {
            ExecuteConsoleCommand("ipconfig /all");
        }

        private void button6_Click(object sender, EventArgs e)
        {
            cmdProcess.Kill();
            cmdProcess.Dispose();
        }

        private void button7_Click(object sender, EventArgs e)
        {
            tracecmd = Interaction.InputBox("Введите ip-адрес или ссылку для проверки. \n Пример: https://example.com/ или 192.168.1.1", "Трассировка", tracecmd);
            MessageBox.Show(tracecmd);
            ExecuteConsoleCommand(@"tracert "+tracecmd);
            tracecmd = null;
        }

        private void button8_Click(object sender, EventArgs e)
        {
            HelpForm helpForm = new HelpForm();
            helpForm.ShowDialog(this);
        }
    }

    // Класс для хранения информации о сети
    [Serializable]
    public class NetworkInfo
    {
        public string IPAddress { get; set; } = "";
        public string SubnetMask { get; set; } = "";
        public string Gateway { get; set; } = "Не указан";
        public List<string> DNSServers { get; set; } = new List<string> { "Не указаны" };

        public override string ToString()
        {
            return $"IP: {IPAddress}\n" +
                   $"Маска: {SubnetMask}\n" +
                   $"Шлюз: {Gateway}\n" +
                   $"DNS: {string.Join(", ", DNSServers)}";
        }
    }

    // Хелпер для получения информации о сети
    public static class NetworkHelper
    {
        public static NetworkInfo GetLocalIPv4Info()
        {
            try
            {
                var networkInterface = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(nic => nic.OperationalStatus == OperationalStatus.Up &&
                                          nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                                          (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                                           nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211));

                if (networkInterface == null)
                    return null;

                var ipProperties = networkInterface.GetIPProperties();

                var unicastAddress = ipProperties.UnicastAddresses
                    .FirstOrDefault(ip => ip.Address.AddressFamily == AddressFamily.InterNetwork &&
                                         !IPAddress.IsLoopback(ip.Address));

                if (unicastAddress == null)
                    return null;

                var gateway = ipProperties.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();

                var dnsServers = ipProperties.DnsAddresses
                    .Where(dns => dns.AddressFamily == AddressFamily.InterNetwork)
                    .Select(dns => dns.ToString())
                    .ToList();

                return new NetworkInfo
                {
                    IPAddress = unicastAddress.Address.ToString(),
                    SubnetMask = unicastAddress.IPv4Mask?.ToString() ?? "255.255.255.0",
                    Gateway = gateway ?? "Не указан",
                    DNSServers = dnsServers.Any() ? dnsServers : new List<string> { "Не указаны" }
                };
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}