using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;
using InteractiveItinerary.Data;
using InteractiveItinerary.Tests;
using Microsoft.VisualStudio.TestPlatform.TestHost;

public sealed class ReorderEndpointTestFixture : IDisposable
{
    public TestSqliteDb TestDb { get; } = new();
    public TestServer Server { get; }
    public HttpClient Client { get; }

    public ReorderEndpointTestFixture()
    {
        var builder = new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddControllers()
                    .AddApplicationPart(typeof(Program).Assembly);

                services.AddSingleton(TestDb.Options);
                services.AddScoped<ItineraryDbContext>(_ => TestDb.CreateContext());

                // Registra qui eventuali Repository / Service dell'itinerario se non registrati in Program
                // es: services.AddScoped<IItineraryRepository, ItineraryRepository>();
                // es: services.AddScoped<IItineraryService, ItineraryService>();

                services.AddAuthentication("TestScheme")
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", _ => { });
                services.AddAuthorization();
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapControllers());
            });

        Server = new TestServer(builder);
        Client = Server.CreateClient();
    }

    public void Dispose()
    {
        Client.Dispose();
        Server.Dispose();
        TestDb.Dispose();
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
                new Claim("sub", "test-user-id")
            };
            var identity = new ClaimsIdentity(claims, "TestScheme");
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, "TestScheme");
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}