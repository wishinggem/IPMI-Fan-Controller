namespace IPMI_Fan_Controller
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddSingleton<IpmiStartupService>();
            builder.Services.AddRazorPages();
            builder.Configuration.AddEnvironmentVariables();

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var ipmiService = scope.ServiceProvider.GetRequiredService<IpmiStartupService>();

                // Fire-and-forget async call
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await ipmiService.InitializeFanAsync();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"IPMI startup error: {ex.Message}");
                    }
                });
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();

            app.UseAuthorization();

            app.MapStaticAssets();
            app.MapRazorPages()
               .WithStaticAssets();

            app.Run();
        }
    }
}
