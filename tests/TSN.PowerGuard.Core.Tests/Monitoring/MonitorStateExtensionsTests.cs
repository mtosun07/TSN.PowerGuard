using System;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class MonitorStateExtensionsTests
    {
        [TestMethod]
        public void ToCode_EveryDefinedState_HasItsOwnCodeThatParsesBack()
        {
            var states = (MonitorState[])Enum.GetValues(typeof(MonitorState));
            Assert.AreEqual(states.Length, states.Select(x => x.ToCode()).Distinct(StringComparer.Ordinal).Count());
            foreach (var state in states)
                Assert.AreEqual(state, MonitorStateExtensions.ParseMonitorState(state.ToCode()));
        }
        [TestMethod]
        [DataRow(MonitorState.LocalNetworkOff, "localNetworkOff")]
        [DataRow(MonitorState.FinalWarning, "finalWarning")]
        [DataRow(MonitorState.None, "none")]
        [DataRow((MonitorState)19, "none")]
        [DataRow((MonitorState)(-1), "none")]
        public void ToCode_DefinedAndUndefinedStates_ReturnTheCodeOrTheCodeOfNone(MonitorState state, string expected) => Assert.AreEqual(expected, state.ToCode());
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("NORMAL")]
        [DataRow("Normal")]
        [DataRow("unknown")]
        public void ParseMonitorState_UnknownCode_ReturnsNone(string code) => Assert.AreEqual(MonitorState.None, MonitorStateExtensions.ParseMonitorState(code));
        [TestMethod]
        public void ToCode_EveryStateExceptNone_HasATextInTheShippedLanguages()
        {
            foreach (var language in new[] { "en", "tr" })
            {
                var translator = Translator.Load(AppPaths.LanguageDirectory, language, CultureInfo.InvariantCulture);
                foreach (var state in ((MonitorState[])Enum.GetValues(typeof(MonitorState))).Where(x => x != MonitorState.None))
                    Assert.IsTrue(translator.Contains("state." + state.ToCode()), language + " " + state);
            }
        }
    }
}