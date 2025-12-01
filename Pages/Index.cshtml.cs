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

        public void OnGet()
        {
            HostName = _config["HOST_NAME"] ?? "Server";
            FanSpeed = int.Parse(_config["PREFERRED_FAN_SPEED"] ?? "30");
        }

        public async Task<IActionResult> OnPostSetFanSpeedAsync()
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
    }
}
