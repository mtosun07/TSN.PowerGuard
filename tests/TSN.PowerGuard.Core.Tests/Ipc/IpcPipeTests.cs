using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Ipc;

namespace TSN.PowerGuard.Tests.Ipc
{
    [TestClass]
    public sealed class IpcPipeTests
    {
        private const int _timeout = 60000;

        private static string CreatePipeName() => "TSN.PowerGuard.Tests." + Guid.NewGuid().ToString("N");
        private static bool WaitFor(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(15));
        private static NamedPipeClientStream Connect(string name)
        {
            var stream = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            stream.Connect(15000);
            return stream;
        }
        private static bool IsClosedByService(NamedPipeClientStream stream) => stream.ReadAsync(new byte[1], 0, 1).Wait(TimeSpan.FromSeconds(15));
        private static byte[] Frame(string json) => BitConverter.GetBytes(Encoding.UTF8.GetByteCount(json)).Concat(Encoding.UTF8.GetBytes(json)).ToArray();

        [TestMethod]
        [Timeout(_timeout)]
        public void Start_ApplicationConnects_GreetsTheServiceWhichRepliesOverTheSameConnection()
        {
            var name = CreatePipeName();
            var sessions = new ConcurrentQueue<int>();
            var replies = new ConcurrentQueue<IpcMessage>();
            using (var server = new IpcServer(name))
            using (var client = new IpcClient(name))
            {
                server.MessageReceived += (sender, e) =>
                {
                    if (e.Message.Type != IpcMessageTypes.Hello)
                        return;
                    sessions.Enqueue(e.Channel.SessionId);
                    e.Channel.Send(IpcMessage.Pause(7));
                };
                client.MessageReceived += (sender, e) => replies.Enqueue(e.Message);
                Assert.IsFalse(client.IsConnected);
                Assert.IsFalse(client.Send(IpcMessage.Resume()));
                server.Start();
                server.Start();
                client.Start();
                client.Start();
                Assert.IsTrue(WaitFor(() => replies.Count == 1));
                Assert.IsTrue(WaitFor(() => client.IsConnected));
                Assert.IsTrue(replies.Single().TryGetMinutes(out var minutes));
                Assert.AreEqual(7, minutes);
                CollectionAssert.AreEqual(new[] { Process.GetCurrentProcess().SessionId }, sessions.ToArray());
                CollectionAssert.AreEqual(new[] { Process.GetCurrentProcess().SessionId }, server.Sessions.ToArray());
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Broadcast_TwoApplications_ReachesBothAndForgetsThemWhenTheyLeave()
        {
            var name = CreatePipeName();
            var first = new ConcurrentQueue<string>();
            var second = new ConcurrentQueue<string>();
            var greetings = 0;
            using (var server = new IpcServer(name))
            {
                server.MessageReceived += (sender, e) => Interlocked.Increment(ref greetings);
                server.Start();
                using (var one = new IpcClient(name))
                using (var two = new IpcClient(name))
                {
                    one.MessageReceived += (sender, e) => first.Enqueue(e.Message.Type);
                    two.MessageReceived += (sender, e) => second.Enqueue(e.Message.Type);
                    one.Start();
                    two.Start();
                    Assert.IsTrue(WaitFor(() => Volatile.Read(ref greetings) == 2));
                    server.Broadcast(IpcMessage.Resume());
                    Assert.IsTrue(WaitFor(() => first.Count == 1 && second.Count == 1));
                    CollectionAssert.AreEqual(new[] { IpcMessageTypes.Resume }, first.ToArray());
                    CollectionAssert.AreEqual(new[] { IpcMessageTypes.Resume }, second.ToArray());
                    Assert.AreEqual(1, server.Sessions.Count);
                }
                Assert.IsTrue(WaitFor(() => server.Sessions.Count == 0));
                server.Broadcast(IpcMessage.Resume());
                Assert.ThrowsException<ArgumentNullException>(() => server.Broadcast(null));
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Send_ManyMessagesInARow_ArriveInTheOrderTheyWereSent()
        {
            var name = CreatePipeName();
            var received = new ConcurrentQueue<int>();
            using (var server = new IpcServer(name))
            using (var client = new IpcClient(name))
            {
                server.MessageReceived += (sender, e) =>
                {
                    if (e.Message.TryGetMinutes(out var minutes))
                        received.Enqueue(minutes);
                };
                server.Start();
                client.Start();
                Assert.IsTrue(WaitFor(() => client.IsConnected));
                foreach (var minutes in Enumerable.Range(1, 200))
                    Assert.IsTrue(client.Send(IpcMessage.Pause(minutes)));
                Assert.IsTrue(WaitFor(() => received.Count == 200));
                CollectionAssert.AreEqual(Enumerable.Range(1, 200).ToArray(), received.ToArray());
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public async Task MessageReceived_MessageOfAnotherVersionThenSomethingThatIsNotAMessage_AnswersIncompatibleThenClosesOnlyThatConnection()
        {
            var name = CreatePipeName();
            var received = new ConcurrentQueue<string>();
            using (var server = new IpcServer(name))
            {
                server.MessageReceived += (sender, e) => received.Enqueue(e.Message.Type);
                server.Start();
                using (var stream = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous))
                using (var client = new IpcClient(name))
                {
                    await stream.ConnectAsync(15000).ConfigureAwait(false);
                    var outdated = Frame("{\"v\":1,\"type\":\"pause\",\"minutes\":5}");
                    await stream.WriteAsync(outdated, 0, outdated.Length).ConfigureAwait(false);
                    Assert.AreEqual(IpcMessageTypes.Incompatible, (await IpcFraming.ReadAsync(stream).ConfigureAwait(false)).Type);
                    client.Start();
                    Assert.IsTrue(WaitFor(() => received.Count == 1));
                    await stream.WriteAsync(new byte[4], 0, 4).ConfigureAwait(false);
                    Assert.IsNull(await IpcFraming.ReadAsync(stream).ConfigureAwait(false));
                    Assert.IsTrue(client.Send(IpcMessage.Resume()));
                    Assert.IsTrue(WaitFor(() => received.Count == 2));
                    CollectionAssert.AreEqual(new[] { IpcMessageTypes.Hello, IpcMessageTypes.Resume }, received.ToArray());
                }
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Start_SessionOpensMoreConnectionsThanAllowed_ClosesOnlyTheNewOneUntilAnotherLeaves()
        {
            var name = CreatePipeName();
            var hello = Frame(IpcMessage.Hello().ToString());
            var received = 0;
            using (var server = new IpcServer(name, new IpcLimits(2, 64, TimeSpan.FromMinutes(1), 256, 10)))
            {
                server.MessageReceived += (sender, e) => Interlocked.Increment(ref received);
                server.Start();
                using (var first = Connect(name))
                {
                    using (Connect(name))
                    using (var third = Connect(name))
                        Assert.IsTrue(IsClosedByService(third));
                    first.Write(hello, 0, hello.Length);
                    Assert.IsTrue(WaitFor(() => Volatile.Read(ref received) == 1));
                    Assert.IsTrue(WaitFor(() =>
                    {
                        using (var next = Connect(name))
                            try
                            {
                                next.Write(hello, 0, hello.Length);
                                return SpinWait.SpinUntil(() => Volatile.Read(ref received) == 2, 500);
                            }
                            catch (IOException)
                            {
                                return false;
                            }
                    }));
                }
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Start_ConnectionThatSendsNothing_IsClosedWhileTheOneThatGreetedStays()
        {
            var name = CreatePipeName();
            var received = 0;
            using (var server = new IpcServer(name, new IpcLimits(8, 64, TimeSpan.FromSeconds(1), 256, 10)))
            using (var client = new IpcClient(name))
            {
                server.MessageReceived += (sender, e) => Interlocked.Increment(ref received);
                server.Start();
                client.Start();
                Assert.IsTrue(WaitFor(() => Volatile.Read(ref received) == 1));
                using (var silent = Connect(name))
                    Assert.IsTrue(IsClosedByService(silent));
                Assert.IsTrue(client.Send(IpcMessage.Resume()));
                Assert.IsTrue(WaitFor(() => Volatile.Read(ref received) == 2));
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void MessageReceived_SessionSendsMoreThanItsBudget_StopsReportingAlsoAfterReconnecting()
        {
            var name = CreatePipeName();
            var received = 0;
            using (var server = new IpcServer(name, new IpcLimits(8, 64, TimeSpan.FromMinutes(1), 5, 0)))
            {
                server.MessageReceived += (sender, e) => Interlocked.Increment(ref received);
                server.Start();
                var hellos = Enumerable.Repeat(Frame(IpcMessage.Hello().ToString()), 10).SelectMany(x => x).ToArray();
                using (var stream = Connect(name))
                {
                    stream.Write(hellos, 0, hellos.Length);
                    Assert.IsTrue(IsClosedByService(stream));
                }
                using (var again = Connect(name))
                    Assert.IsTrue(IsClosedByService(again));
                Assert.AreEqual(4, Volatile.Read(ref received));
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Send_ApplicationDoesNotRead_ClosesTheConnectionAtOneMegabyte()
        {
            var name = CreatePipeName();
            var message = IpcMessage.TrustDevice(new string('a', 60000));
            var sent = 0;
            var closed = 0;
            using (var server = new IpcServer(name))
            {
                server.MessageReceived += (sender, e) =>
                {
                    while (sent < 256 && e.Channel.Send(message))
                        sent++;
                    Volatile.Write(ref closed, e.Channel.IsOpen ? -1 : 1);
                };
                server.Start();
                using (var stream = Connect(name))
                {
                    var hello = Frame(IpcMessage.Hello().ToString());
                    stream.Write(hello, 0, hello.Length);
                    Assert.IsTrue(WaitFor(() => Volatile.Read(ref closed) != 0));
                    Assert.AreEqual(1, closed);
                    Assert.IsTrue(sent >= 17 && sent <= 20, sent.ToString(CultureInfo.InvariantCulture));
                }
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Start_ApplicationsConnectAndLeaveAtOnce_NeverLeavesTheNameFree()
        {
            var name = CreatePipeName();
            var taken = 0;
            var attempts = 0;
            using (var server = new IpcServer(name, new IpcLimits(8, 64, TimeSpan.FromMinutes(1), int.MaxValue, 0)))
            using (var stop = new ManualResetEventSlim())
            {
                server.Start();
                Connect(name).Dispose();
                var taker = Task.Run(() =>
                {
                    while (!stop.IsSet)
                        try
                        {
                            attempts++;
                            using (new NamedPipeServerStream(name, PipeDirection.InOut, 1))
                                taken++;
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                        }
                });
                for (var i = 0; i < 40; i++)
                    Connect(name).Dispose();
                stop.Set();
                taker.Wait();
                Assert.IsTrue(attempts > 100);
                Assert.AreEqual(0, taken);
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Fault_NameIsUsedByAnotherPipe_IsReportedUntilTheNameIsFree()
        {
            var name = CreatePipeName();
            var changes = 0;
            using (var server = new IpcServer(name))
            using (var client = new IpcClient(name))
            {
                server.FaultChanged += (sender, e) => Interlocked.Increment(ref changes);
                using (new NamedPipeServerStream(name, PipeDirection.InOut, 1))
                {
                    server.Start();
                    Assert.IsTrue(WaitFor(() => server.Fault != null));
                }
                Assert.IsTrue(WaitFor(() => server.Fault == null));
                Assert.AreEqual(2, Volatile.Read(ref changes));
                client.Start();
                Assert.IsTrue(WaitFor(() => client.IsConnected));
            }
        }
        [TestMethod]
        [Timeout(_timeout)]
        public void Start_ServiceStartsLaterAndRestarts_ApplicationConnectsEachTime()
        {
            var name = CreatePipeName();
            var changes = 0;
            using (var client = new IpcClient(name))
            {
                client.ConnectionChanged += (sender, e) => Interlocked.Increment(ref changes);
                client.Start();
                Thread.Sleep(300);
                Assert.IsFalse(client.IsConnected);
                using (var server = new IpcServer(name))
                {
                    server.Start();
                    Assert.IsTrue(WaitFor(() => client.IsConnected));
                    Assert.IsTrue(WaitFor(() => Volatile.Read(ref changes) == 1));
                }
                Assert.IsTrue(WaitFor(() => !client.IsConnected));
                Assert.IsFalse(client.Send(IpcMessage.Resume()));
                var greetings = 0;
                using (var server = new IpcServer(name))
                {
                    server.MessageReceived += (sender, e) => Interlocked.Increment(ref greetings);
                    server.Start();
                    Assert.IsTrue(WaitFor(() => Volatile.Read(ref greetings) == 1));
                    Assert.IsTrue(WaitFor(() => client.IsConnected));
                    Assert.IsTrue(WaitFor(() => Volatile.Read(ref changes) == 3));
                }
            }
        }
    }
}