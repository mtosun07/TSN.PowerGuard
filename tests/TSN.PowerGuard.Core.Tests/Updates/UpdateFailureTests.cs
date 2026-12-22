using System;
using System.ComponentModel;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard.Tests.Updates
{
    [TestClass]
    public sealed class UpdateFailureTests
    {
        [TestMethod]
        public void Classify_RequestFailures_SeparatesNoConnectionFromRefusal()
        {
            Assert.AreEqual(UpdateFailureKind.Connection, UpdateFailure.Classify(new HttpRequestException("x", new WebException("x", WebExceptionStatus.NameResolutionFailure))));
            Assert.AreEqual(UpdateFailureKind.Server, UpdateFailure.Classify(new HttpRequestException("Response status code does not indicate success: 403.")));
            Assert.AreEqual(UpdateFailureKind.Connection, UpdateFailure.Classify(new TaskCanceledException()));
        }
        [TestMethod]
        public void Classify_SetupStartFailures_SeparatesDeclinedApproval()
        {
            Assert.AreEqual(UpdateFailureKind.ApprovalDeclined, UpdateFailure.Classify(new Win32Exception(1223)));
            Assert.AreEqual(UpdateFailureKind.SetupNotStarted, UpdateFailure.Classify(new Win32Exception(5)));
        }
        [TestMethod]
        public void Describe_ExceptionWithCause_HoldsTypesAndCodesWithoutMessages()
        {
            var description = UpdateFailure.Describe(new UnauthorizedAccessException(@"Access to 'C:\Users\someone\file' is denied.", new Win32Exception(5, "secret")));
            Assert.AreEqual("UnauthorizedAccessException (0x80070005) > Win32Exception (Win32 5)", description);
        }
    }
}