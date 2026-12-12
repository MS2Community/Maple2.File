using System.Text.RegularExpressions;
using Maple2.File.Parser.Tools;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class SanitizerAiTest {
    // The battleEnd summon in AI_DevilHugeRed.xml, verbatim. Its comment says Bella summons the
    // Devilin Chief and leaves, and lifeTime is authored in seconds, so the expected value is 15.6 s
    // rounded to a whole second.
    private const string BELLA_SUMMON = "<node name=\"summon\" npcId=\"2\" npcCount=\"1\" npcCountMax=\"1\" group=\"101\" master=\"None\" lifeTime=\"15.6\" summonPos=\"4050, -2400, 2900\" summonRot=\"0,0,-50\" />";

    [TestMethod]
    public void BellaSummonLifeTimeIsWholeSeconds() {
        string sanitized = Sanitizer.SanitizeAi(BELLA_SUMMON);

        Match lifeTime = Regex.Match(sanitized, " lifeTime=\"([^\"]*)\"");
        Assert.IsTrue(lifeTime.Success);
        Assert.IsTrue(int.TryParse(lifeTime.Groups[1].Value, out int seconds));
        Assert.AreEqual(16, seconds);
    }
}
