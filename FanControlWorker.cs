namespace IPMI_Fan_Controller
{
    public class FanControlWorker : BackgroundService
    {
        private readonly IpmiStartupService _ipmiService;
        private readonly ILogger<FanControlWorker> _logger;

        // Define your interval here (e.g., every 5 minutes)
        private readonly TimeSpan _period = TimeSpan.FromMinutes(5);

        public FanControlWorker(IpmiStartupService ipmiService, ILogger<FanControlWorker> logger)
        {
            _ipmiService = ipmiService;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // 1. Run the initialization immediately upon startup
            try
            {
                _logger.LogInformation("Initializing Fan Control...");
                await _ipmiService.InitializeFanAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize IPMI service.");
            }

            // 2. Set up a timer to run periodically
            using PeriodicTimer timer = new PeriodicTimer(_period);

            // This loop runs as long as the application is running
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    _logger.LogInformation("Running periodic fan check...");
                    await _ipmiService.SetFanToCurrentSpeed();
                }
                catch (Exception ex)
                {
                    // Catch errors here so the background worker doesn't crash the whole app
                    _logger.LogError(ex, "Error occurred during periodic fan update.");
                }
            }
        }
    }
}
