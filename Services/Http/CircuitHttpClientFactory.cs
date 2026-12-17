using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace IurixBlazor.Services.Http;

/// <summary>Uses pooled transports and attaches the legacy bearer handler in the current circuit.</summary>
public sealed class CircuitHttpClientFactory(
    IHttpMessageHandlerFactory transports,
    IOptionsMonitor<HttpClientFactoryOptions> options,
    IServiceProvider circuit) : IHttpClientFactory
{
    public HttpClient CreateClient(string name)
    {
        var transport = transports.CreateHandler(name);
        HttpClient client;
        if (name == "Api")
        {
            var handler = circuit.GetRequiredService<JwtAuthorizationMessageHandler>();
            handler.InnerHandler = transport;
            client = new HttpClient(handler, disposeHandler: true);
        }
        else
        {
            client = new HttpClient(transport, disposeHandler: false);
        }

        foreach (var configure in options.Get(name).HttpClientActions)
            configure(client);

        return client;
    }
}
