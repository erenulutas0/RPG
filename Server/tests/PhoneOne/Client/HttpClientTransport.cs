// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PhoneOne.Client
{
    // ITransport over System.Net.Http.HttpClient (available to Unity's .NET Standard 2.1 profile). A timeout or a failed
    // connection is a TransportException; any HTTP status is an answer.
    public sealed class HttpClientTransport : ITransport
    {
        private readonly HttpClient _http;
        private readonly TimeSpan _callLimit;

        // The client's own Timeout bounds every call, the save's too: TransportRequest.TimeoutSeconds can only shorten it.
        public HttpClientTransport(HttpClient http)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _callLimit = Timeout.InfiniteTimeSpan;
        }

        // callLimit bounds each call that names no limit of its own; the client's Timeout is lifted, so it must not have sent
        // anything yet.
        public HttpClientTransport(HttpClient http, TimeSpan callLimit) : this(http)
        {
            http.Timeout = Timeout.InfiniteTimeSpan;
            _callLimit = callLimit;
        }

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Path);
            foreach (KeyValuePair<string, string> header in request.Headers)
                message.Headers.TryAddWithoutValidation(header.Key, header.Value);
            if (request.Body != null)
                message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            TimeSpan most = request.TimeoutSeconds > 0 ? TimeSpan.FromSeconds(request.TimeoutSeconds) : _callLimit;
            if (most != Timeout.InfiniteTimeSpan)
                limit.CancelAfter(most);
            try
            {
                using HttpResponseMessage response = await _http.SendAsync(message, limit.Token).ConfigureAwait(false);
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                TimeSpan? retryAfter = response.Headers.RetryAfter?.Delta;
                return new TransportResponse
                {
                    Status = (int)response.StatusCode, Body = body,
                    RetryAfterSeconds = retryAfter.HasValue ? (int)Math.Ceiling(retryAfter.Value.TotalSeconds) : 0,
                };
            }
            catch (HttpRequestException e)
            {
                throw new TransportException("The request failed.", e);
            }
            catch (TaskCanceledException e) when (!cancellation.IsCancellationRequested)
            {
                throw new TransportException("The request timed out.", e);
            }
        }
    }
}
