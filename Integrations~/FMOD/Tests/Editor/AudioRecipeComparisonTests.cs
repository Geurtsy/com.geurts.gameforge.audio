// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Reflection;
using Geurts.GameForge.Audio.Editor;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Geurts.GameForge.Audio.Tests
{
    /// <summary>Exercises Audio Recipe Comparison behavior with isolated inputs and owned fixture cleanup.</summary>
    [Category("AudioHeadless")]
    public sealed class AudioRecipeComparisonTests
    {
        /// <summary>Accepts Studio JavaScript's integer/float normalization without accepting actual recipe drift.</summary>
        /// <param name="source">Caller-supplied string input selecting the source for this operation.</param>
        /// <param name="native">Caller-supplied string input selecting the native for this operation.</param>
        /// <param name="expected">Caller-supplied bool input selecting the expected for this operation.</param>
        [TestCase("{\"gain\":1.0,\"nested\":[20.0]}", "{\"nested\":[20],\"gain\":1}", true)]
        [TestCase("{\"gain\":0.25}", "{\"gain\":0.26}", false)]
        [TestCase("{\"gain\":1}", "{\"gain\":true}", false)]
        [TestCase("{\"gain\":1}", "{\"gain\":\"1\"}", false)]
        [TestCase("{\"sources\":[\"first\",\"second\"]}", "{\"sources\":[\"second\",\"first\"]}", false)]
        [TestCase("{\"gain\":1}", "{\"gain\":1,\"extra\":0}", false)]
        public void NumericRepresentationDoesNotChangeRecipeMeaning(string source, string native, bool expected)
        {
            var compare = typeof(AudioContentImport).GetMethod("EquivalentRecipe", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(compare.Invoke(null, new object[] { JObject.Parse(source), JObject.Parse(native) }), Is.EqualTo(expected));
        }
    }
}
