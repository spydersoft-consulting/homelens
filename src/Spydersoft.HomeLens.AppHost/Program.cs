const int HostPort = 8580;
const int VitePort = 5380;

var builder = DistributedApplication.CreateBuilder(args);

var host = builder.AddProject<Projects.Spydersoft_HomeLens_Host>("host", launchProfileName: "http")
    .WithEndpoint("http", e => { e.Port = HostPort; e.TargetPort = HostPort; e.IsProxied = false; })
    .WithEnvironment("Telemetry__Log__Type", "otlp")
    .WithEnvironment("Telemetry__Metrics__Type", "otlp")
    .WithEnvironment("Telemetry__Trace__Type", "otlp")
    .WithHttpHealthCheck("/livez", endpointName: "http");

builder.AddViteApp("shell", "../../web/shell")
    .WithYarn()
    .WithEnvironment("HOST_URL", "http://localhost:" + HostPort)
    .WithEndpoint("http", e => { e.Port = VitePort; e.IsProxied = false; })
    .WaitFor(host);

await builder.Build().RunAsync();
