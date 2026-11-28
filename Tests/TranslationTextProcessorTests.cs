using System;
using System.Threading;
using System.Threading.Tasks;
using CUTranslator.Translation;
using Xunit;

namespace CUTranslator.Translation.Tests
{
    public class TranslationTextProcessorTests
    {
        [Fact]
        public async Task TranslateAsync_PreservesMarkupPlaceholdersAndWhitespace()
        {
            var provider = new FakeProvider(text =>
                text.Replace("Press", "按下").Replace("Continue", "继续"));
            const string source = "  <color=#ff0000>Press {0}</color>\nContinue  ";

            string result = await TranslationTextProcessor.TranslateAsync(
                source, provider, CancellationToken.None);

            Assert.Equal("  <color=#ff0000>按下 {0}</color>\n继续  ", result);
            Assert.Equal(1, provider.CallCount);
            Assert.Contains("[[[CU_KEEP_0000]]]", provider.LastInput);
        }

        [Theory]
        [InlineData("已经翻译")]
        [InlineData("日本語")]
        [InlineData("Café")]
        [InlineData("{0} %s &amp; <b></b>")]
        [InlineData("FPS: 60")]
        [InlineData("60.5 FPS")]
        [InlineData("<color=yellow>FPS: 60</color>")]
        [InlineData("136m")]
        [InlineData("136 m")]
        [InlineData("120 mmHg")]
        [InlineData("9.8 m/s^2")]
        [InlineData("3 L/min")]
        [InlineData("5 kg")]
        [InlineData("20 °C")]
        [InlineData("70 mph")]
        [InlineData("3.5 kWh")]
        [InlineData("5 km/h")]
        [InlineData("5 m/s")]
        [InlineData("30 cm H2O")]
        [InlineData("50 MB")]
        [InlineData("5 mmol/L")]
        [InlineData("5 mEq/L")]
        [InlineData("500 IU/mL")]
        [InlineData("mmHg")]
        [InlineData("kg")]
        [InlineData("I")]
        [InlineData("II")]
        [InlineData("III")]
        [InlineData("aVL")]
        [InlineData("aVR")]
        [InlineData("avF")]
        [InlineData("I II III aVL aVR avF")]
        [InlineData("V1, V2, V3")]
        [InlineData("简体中文")]
        [InlineData("Press 开始")]
        public async Task TranslateAsync_DoesNotSendNonEnglishContent(string source)
        {
            var provider = new FakeProvider(text => text);

            string result = await TranslationTextProcessor.TranslateAsync(
                source, provider, CancellationToken.None);

            Assert.Equal(source, result);
            Assert.Equal(0, provider.CallCount);
        }

        [Fact]
        public async Task TranslateAsync_PreservesMeasurementsInsideEnglishText()
        {
            var provider = new FakeProvider(text =>
                text.Replace("The room is", "房间有").Replace("tall", "高"));
            const string source = "The room is 5m tall.";

            string result = await TranslationTextProcessor.TranslateAsync(
                source, provider, CancellationToken.None);

            Assert.Equal("房间有 5m 高.", result);
            Assert.DoesNotContain("5m", provider.LastInput);
        }

        [Fact]
        public async Task TranslateAsync_PreservesUnitAbbreviationsInsideText()
        {
            var provider = new FakeProvider(text =>
                text.Replace("Pressure: ", "压力："));
            const string source = "Pressure: 120 mmHg";

            string result = await TranslationTextProcessor.TranslateAsync(
                source, provider, CancellationToken.None);

            Assert.Equal("压力：120 mmHg", result);
            Assert.DoesNotContain("mmHg", provider.LastInput);
        }

        [Fact]
        public async Task TranslateAsync_PreservesEcgLeadLabelsInsideEnglishText()
        {
            var provider = new FakeProvider(text =>
                text.Replace("show ST changes", "显示 ST 改变"));
            const string source = "ECG leads I, II, III, aVL, aVR, avF show ST changes";

            string result = await TranslationTextProcessor.TranslateAsync(
                source, provider, CancellationToken.None);

            Assert.Equal(
                "ECG leads I, II, III, aVL, aVR, avF 显示 ST 改变",
                result);
            Assert.DoesNotContain(" I,", provider.LastInput);
            Assert.DoesNotContain(" II,", provider.LastInput);
            Assert.DoesNotContain(" III,", provider.LastInput);
            Assert.DoesNotContain("aVL", provider.LastInput);
            Assert.DoesNotContain("aVR", provider.LastInput);
            Assert.DoesNotContain("avF", provider.LastInput);
        }

        [Theory]
        [InlineData("Assembly-CSharp", true)]
        [InlineData("Assembly-CSharp-firstpass", true)]
        [InlineData("Assembly-CSharp-Mod", false)]
        [InlineData("ExampleMod", false)]
        public void IsVanillaGameAssembly_ClassifiesExpectedAssemblies(
            string assemblyName,
            bool expected)
        {
            Assert.Equal(
                expected,
                TranslationOriginDetector.IsVanillaGameAssembly(assemblyName));
        }

        [Fact]
        public async Task TranslateAsync_RejectsMissingProtectedMarker()
        {
            var provider = new FakeProvider(text =>
                text.Replace("[[[CU_KEEP_0000]]]", "[lost]"));

            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => TranslationTextProcessor.TranslateAsync(
                    "Press {0}", provider, CancellationToken.None));

            Assert.Contains("protected formatting token", error.Message);
        }

        [Fact]
        public async Task TranslateAsync_RejectsReorderedProtectedMarkers()
        {
            var provider = new FakeProvider(text =>
                text.Replace("[[[CU_KEEP_0000]]]", "[[[FIRST]]]")
                    .Replace("[[[CU_KEEP_0001]]]", "[[[CU_KEEP_0000]]]")
                    .Replace("[[[FIRST]]]", "[[[CU_KEEP_0001]]]"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => TranslationTextProcessor.TranslateAsync(
                    "<b>Press</b> {0}", provider, CancellationToken.None));
        }

        private sealed class FakeProvider : ITranslationProvider
        {
            private readonly Func<string, string> _translate;

            public FakeProvider(Func<string, string> translate)
            {
                _translate = translate;
            }

            public int CallCount { get; private set; }
            public string LastInput { get; private set; }

            public Task<string> TranslateAsync(
                string text,
                CancellationToken cancellationToken)
            {
                CallCount++;
                LastInput = text;
                return Task.FromResult(_translate(text));
            }

            public Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(true);
            }
        }
    }
}
