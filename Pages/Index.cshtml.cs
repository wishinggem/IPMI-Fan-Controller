using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Diagnostics;

namespace IPMI_Fan_Controller.Pages
{
    public class IndexModel : PageModel
    {
        private readonly ILogger<IndexModel> _logger;
        private readonly IConfiguration _config;

        [BindProperty]
        public int FanSpeed { get; set; } = 30;

        public string StatusMessage { get; set; } = "";

        [BindProperty]
        public string HostName { get; set; } = "";

        public IndexModel(ILogger<IndexModel> logger, IConfiguration config)
        {
            _logger = logger;
            _config = config;
        }

        public async Task OnGetAsync()
        {
            HostName = _config["HOST_NAME"] ?? "Server";

            var host = _config["IDRAC_HOST"];
            var user = _config["IDRAC_USER"];
            var pass = _config["IDRAC_PASS"];
            int currentStartingFanSpeed = await GetFanSpeed(host, user, pass) ?? -1;
            if (currentStartingFanSpeed != -1)
            {
                FanSpeed = currentStartingFanSpeed;
            }
            else
            {
                FanSpeed = int.Parse(_config["PREFERRED_FAN_SPEED"] ?? "30");
            }

            
            ViewData["CPUTemp"] = GetCpuTemperature(host, user, pass);
            ViewData["FanRPM"] = GetFanSpeed(host, user, pass);
        }

        public async Task<IActionResult> OnPostSetFanSpeedAsync()
        {
            _logger.LogInformation($"Attempting to set fan speed: {FanSpeed}");
            var host = _config["IDRAC_HOST"];
            var user = _config["IDRAC_USER"];
            var pass = _config["IDRAC_PASS"];

            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
            {
                StatusMessage = "Error: iDRAC credentials not configured";
                return Page();
            }

            try
            {
                // Enable manual fan control
                await RunIpmiCommand(host, user, pass, "raw 0x30 0x30 0x01 0x00");

                // Set fan speed (0x00-0x64 = 0-100%)
                var hexSpeed = FanSpeed.ToString("X2");
                await RunIpmiCommand(host, user, pass, $"raw 0x30 0x30 0x02 0xff 0x{hexSpeed}");

                StatusMessage = $"Fan speed set to {FanSpeed}%";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
                _logger.LogError(ex, "Failed to set fan speed");
            }
            IpmiStartupService.currentFanSpeed = FanSpeed;
            return Page();
        }

        public async Task<IActionResult> OnPostSetAutoAsync()
        {
            var host = _config["IDRAC_HOST"];
            var user = _config["IDRAC_USER"];
            var pass = _config["IDRAC_PASS"];

            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
            {
                StatusMessage = "Error: iDRAC credentials not configured";
                return Page();
            }

            try
            {
                // Disable manual fan control (return to automatic)
                await RunIpmiCommand(host, user, pass, "raw 0x30 0x30 0x01 0x01");
                StatusMessage = "Fan control set to automatic";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
                _logger.LogError(ex, "Failed to set auto mode");
            }
            IpmiStartupService.currentFanSpeed = await GetFanSpeed(host, user, pass);
            return Page();
        }

        private async Task<string> RunIpmiCommand(string host, string user, string pass, string command)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "ipmitool",
                Arguments = $"-I lanplus -H {host} -U {user} -P {pass} {command}",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null)
                throw new Exception("Failed to start ipmitool process");

            var output = await process.StandardOutput.ReadToEndAsync();
            var error = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
                throw new Exception($"ipmitool failed: {error}");

            return output;
        }

        public async Task<double?> GetCpuTemperature(string host, string user, string pass)
        {
            // Command to list only temperature sensors
            string command = "sdr type temperature";
            string rawData;

            try
            {
                rawData = await RunIpmiCommand(host, user, pass, command);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error retrieving temperature data: {ex.Message}");
                return null;
            }

            // Keywords to identify CPU or Core temperature sensors
            var cpuKeywords = new[] { "CPU", "Core", "Processor", "P1", "P2" };

            var lines = rawData.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                // 1. Check if the sensor name contains a CPU keyword
                if (cpuKeywords.Any(k => line.Contains(k, StringComparison.OrdinalIgnoreCase)))
                {
                    // The format is typically: "Name | 01h | ok | 07.1 | **45 degrees C** | non-discrete"
                    var parts = line.Split('|', StringSplitOptions.TrimEntries);

                    if (parts.Length >= 5)
                    {
                        // The fifth part contains the reading and unit (e.g., "45 degrees C")
                        string readingAndUnit = parts[4];

                        // Extract just the numeric part
                        var numericPart = readingAndUnit.Split(' ')[0];

                        if (double.TryParse(numericPart, out double temp))
                        {
                            // Return the first valid CPU temp found
                            Console.WriteLine($"Found Temperature Sensor: {parts[0].Trim()} = {temp}°C");
                            return temp;
                        }
                    }
                }
            }

            Console.WriteLine("No primary CPU temperature sensor found in the output.");
            return null;
        }

        public async Task<int?> GetFanSpeed(string host, string user, string pass)
        {
            // Command to list only fan sensors
            string command = "sdr type fan";
            string rawData;

            try
            {
                rawData = await RunIpmiCommand(host, user, pass, command);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error retrieving fan speed data: {ex.Message}");
                return null;
            }

            var lines = rawData.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                // Fan lines will always contain "RPM" in the reading section
                if (line.Contains("RPM", StringComparison.OrdinalIgnoreCase))
                {
                    // The format is typically: "Name | 01h | ok | 10.1 | **1500 RPM** | discrete"
                    var parts = line.Split('|', StringSplitOptions.TrimEntries);

                    if (parts.Length >= 5)
                    {
                        // The fifth part contains the reading and unit (e.g., "1500 RPM")
                        string readingAndUnit = parts[4];

                        // Extract just the numeric part
                        var numericPart = readingAndUnit.Split(' ')[0];

                        if (int.TryParse(numericPart, out int rpm))
                        {
                            // Return the first valid fan speed found
                            Console.WriteLine($"Found Fan Sensor: {parts[0].Trim()} = {rpm} RPM");
                            return rpm;
                        }
                    }
                }
            }

            Console.WriteLine("No valid fan speed sensor found in the output.");
            return null;
        }
    }
}
