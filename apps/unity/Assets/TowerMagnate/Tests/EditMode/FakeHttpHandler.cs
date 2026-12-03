using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>What the handler saw of one request, copied before HttpClient disposes it.</summary>
    public sealed class RecordedRequest
    {
        public HttpMethod Method = HttpMethod.Get;
        public Uri? Uri;
        public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public byte[] Body = Array.Empty<byte>();
    }

    /// <summary>Content that fails when its body is read, and remembers when it is disposed.</summary>
    public sealed class UnreadableContent : HttpContent
    {
        public bool Disposed;
        readonly Exception error;

        public UnreadableContent(Exception? error = null)
        {
            this.error = error ?? new InvalidOperationException("The body was read.");
        }

        protected override Task SerializeToStreamAsync(System.IO.Stream stream, TransportContext? context) =>
            throw error;

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    /// <summary>Records requests and answers from a queue. No network.</summary>
    public sealed class FakeHttpHandler : HttpMessageHandler
    {
        readonly Queue<Func<HttpResponseMessage>> queue = new Queue<Func<HttpResponseMessage>>();

        public readonly List<RecordedRequest> Requests = new List<RecordedRequest>();

        /// <summary>Wait before answering. Infinite means only the cancellation of the request releases it.</summary>
        public TimeSpan Delay = TimeSpan.Zero;

        public RecordedRequest Last => Requests[Requests.Count - 1];

        public FakeHttpHandler Enqueue(HttpResponseMessage response)
        {
            queue.Enqueue(() => response);
            return this;
        }

        public FakeHttpHandler Json(HttpStatusCode status, string json, params (string, string)[] headers)
        {
            var response = new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
            foreach (var (name, value) in headers) response.Headers.TryAddWithoutValidation(name, value);
            return Enqueue(response);
        }

        public FakeHttpHandler Bytes(HttpStatusCode status, byte[] body, params (string, string)[] headers)
        {
            var response = new HttpResponseMessage(status) { Content = new ByteArrayContent(body) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            foreach (var (name, value) in headers) response.Headers.TryAddWithoutValidation(name, value);
            return Enqueue(response);
        }

        public FakeHttpHandler Status(HttpStatusCode status) => Enqueue(new HttpResponseMessage(status));

        public FakeHttpHandler Fail(Exception error)
        {
            queue.Enqueue(() => throw error);
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var recorded = new RecordedRequest { Method = request.Method, Uri = request.RequestUri };
            foreach (var header in request.Headers) recorded.Headers[header.Key] = string.Join(",", header.Value);
            if (request.Content != null)
            {
                foreach (var header in request.Content.Headers) recorded.Headers[header.Key] = string.Join(",", header.Value);
                recorded.Body = await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
            Requests.Add(recorded);
            if (Delay != TimeSpan.Zero) await Task.Delay(Delay, cancellationToken).ConfigureAwait(false);
            if (queue.Count == 0) throw new InvalidOperationException("No response queued for " + request.Method + " " + request.RequestUri);
            return queue.Dequeue()();
        }
    }
}
