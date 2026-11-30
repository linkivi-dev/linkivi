using Linkivi.Host;

var builder = WebApplication.CreateBuilder(args);
builder.AddLinkiviServices();

var app = builder.Build();
app.UseLinkiviPipeline();
await app.MigrateOnStartupAsync();
await app.RunAsync();

/// <summary>Entry point, public so that integration tests can start the host.</summary>
public partial class Program;
