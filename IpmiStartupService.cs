using System.Diagnostics;

namespace IPMI_Fan_Controller
{
    public class IpmiStartupService
    {
        private readonly IConfiguration _config;

        public static int? currentFanSpeed = 0;

        public IpmiStartupService(IConfiguration config)
        {
            _config = config;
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

        public async Task InitializeFanAsync()
        {
            var host = _config["IDRAC_HOST"];
            var user = _config["IDRAC_USER"];
            var pass = _config["IDRAC_PASS"];
            var preferedSpeed = int.Parse(_config["PREFERRED_FAN_SPEED"] ?? "30");

            //enable manual fan control
            await RunIpmiCommand(host, user, pass, "raw 0x30 0x30 0x01 0x00");

            // Set fan speed (0x00-0x64 = 0-100%)
            var hexSpeed = preferedSpeed.ToString("X2");
            await RunIpmiCommand(host, user, pass, $"raw 0x30 0x30 0x02 0xff 0x{hexSpeed}");
            Console.WriteLine("Running Startup Control");
        }

        public async Task SetFanToCurrentSpeed()
        {
            var host = _config["IDRAC_HOST"];
            var user = _config["IDRAC_USER"];
            var pass = _config["IDRAC_PASS"];

            //read currnt manually set speed from a file. if no file found or not set it will default to the prefered speed

            int speed = int.Parse(_config["PREFERRED_FAN_SPEED"] ?? "30");

            if (currentFanSpeed > 2)
            {
                speed = currentFanSpeed ?? int.Parse(_config["PREFERRED_FAN_SPEED"] ?? "30");
            }

            //enable manual fan control
            await RunIpmiCommand(host, user, pass, "raw 0x30 0x30 0x01 0x00");

            // Set fan speed (0x00-0x64 = 0-100%)
            var hexSpeed = speed.ToString("X2");
            await RunIpmiCommand(host, user, pass, $"raw 0x30 0x30 0x02 0xff 0x{hexSpeed}");
            Console.WriteLine("Running Periodic Set Control");
        }
    }
}
