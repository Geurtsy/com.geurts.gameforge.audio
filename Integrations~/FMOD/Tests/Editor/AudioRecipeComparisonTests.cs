// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Reflection;
using Geurts.GameForge.Audio.Editor;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Geurts.GameForge.Audio.Tests
{
    [Category("AudioHeadless")]
    public sealed class AudioRecipeComparisonTests
    {
        /// <summary>Accepts Studio JavaScript's integer/float normalization without accepting actual recipe drift.</summary>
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
