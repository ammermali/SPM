using System.Net.Http.Json;
using InteractiveItinerary.Controllers;
using InteractiveItinerary.Data;
using InteractiveItinerary.Events;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Security;
using InteractiveItinerary.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace InteractiveItinerary.Tests
{
    public abstract class ApiIntegrationTestBase : IDisposable
    {
        protected TestSqliteDb Db { get; } = new();
        private readonly TestServer _server;
        protected HttpClient Client { get; }

        protected ApiIntegrationTestBase()
        {
            var builder = new WebHostBuilder()
                .ConfigureServices(services =>
                {
                    services.AddScoped<ItineraryDbContext>(_ => Db.CreateContext());
                    services.AddScoped<IItineraryRepository, ItineraryRepository>();
                    services.AddScoped<IExperienceRepository, ExperienceRepository>();
                    services.AddScoped<IItineraryService, ItineraryService>();
                    services.AddScoped<IExperienceService, ExperienceService>();

                    // Observer Pattern wiring mirrors Program.cs.
                    services.AddScoped<IItineraryParticipationObserver, LoggingItineraryParticipationObserver>();
                    services.AddScoped<IItineraryEventPublisher, ItineraryEventPublisher>();
                    ConfigureAdditionalServices(services);

                    services.AddAuthentication(HeaderRoleAuthHandler.SchemeName)
                        .AddScheme<AuthenticationSchemeOptions, HeaderRoleAuthHandler>(HeaderRoleAuthHandler.SchemeName, null);
                    services.AddAuthorization(options =>
                    {
                        options.AddPolicy(AuthorizationPolicies.CanCreateItinerary, p => p.RequireRole(AppRoles.Editor));
                        options.AddPolicy(AuthorizationPolicies.CanManageItineraries, p => p.RequireRole(AppRoles.Editor));
                        options.AddPolicy(AuthorizationPolicies.CanProposeExperience, p => p.RequireRole(AppRoles.Operator));
                    });
                    services.AddSingleton<IAuthorizationMiddlewareResultHandler, ApiAuthorizationMiddlewareResultHandler>();

                    services.AddControllers()
                        .AddApplicationPart(typeof(ItinerariesController).Assembly);
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });

            _server = new TestServer(builder);
            Client = _server.CreateClient();
        }

        /// <summary>
        /// Hook for derived test classes to register extra services (e.g. recording observers).
        /// Invoked from the base constructor, so overrides must only rely on field initializers.
        /// </summary>
        protected virtual void ConfigureAdditionalServices(IServiceCollection services)
        {
        }

        protected static HttpRequestMessage Request(HttpMethod method, string url, string? role = null, object? body = null)
        {
            var req = new HttpRequestMessage(method, url);
            if (role is not null)
                req.Headers.Add(HeaderRoleAuthHandler.RoleHeaderName, role);
            if (body is not null)
                req.Content = JsonContent.Create(body);
            return req;
        }

        public void Dispose()
        {
            Client.Dispose();
            _server.Dispose();
            Db.Dispose();
        }
    }
}
