using System.Numerics;
using Maple2.File.Parser;
using Maple2.File.Parser.Enum;
using Maple2.File.Parser.Tools;
using Maple2.File.Parser.Xml.Table;
using Maple2.File.Parser.Xml.Table.Server;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class ServerTableParserTest {
    [TestMethod]
    public void TestNpcScriptCondition() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseNpcScriptCondition()) {
            continue;
        }
    }

    [TestMethod]
    public void TestQuestScriptCondition() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseQuestScriptCondition()) {
            continue;
        }
    }

    [TestMethod]
    public void TestNpcScriptFunction() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseNpcScriptFunction()) {
            continue;
        }
    }

    [TestMethod]
    public void TestQuestScriptFunction() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseQuestScriptFunction()) {
            continue;
        }
    }

    [TestMethod]
    public void TestJobConditionTable() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseJobConditionTable()) {
            continue;
        }
    }

    [TestMethod]
    public void TestScriptEventCondition() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseScriptEventCondition()) {
            continue;
        }
    }


    [TestMethod]
    public void TestUserStats() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseUserStat1()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat10()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat20()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat30()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat40()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat50()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat60()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat70()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat80()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat90()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat100()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat110()) {
            continue;
        }

        foreach ((_, _) in parser.ParseUserStat999()) {
            continue;
        }
    }

    [TestMethod]
    public void TestInstanceField() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseInstanceField()) {
            continue;
        }
    }

    [TestMethod]
    public void TestShopGameInfo() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopGameInfo()) {
            continue;
        }
    }

    [TestMethod]
    public void TestShopGame() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopGame()) {
            continue;
        }
    }

    [TestMethod]
    public void TestShopUgc() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopUgc()) {
            continue;
        }
    }

    [TestMethod]
    public void TestShopBeauty() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopBeauty()) {
            continue;
        }
    }

    [TestMethod]
    public void TestShopBeautyCoupon() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopBeautyCoupon()) {
            continue;
        }
    }

    [TestMethod]
    public void TestShopBeautySpecialHair() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopBeautySpecialHair()) {
            continue;
        }
    }

    [TestMethod]
    public void TestBonusGame() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _, _) in parser.ParseBonusGame()) {
            continue;
        }
    }

    [TestMethod]
    public void TestBonusGameDrop() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _, _) in parser.ParseBonusGameDrop()) {
            continue;
        }
    }

    [TestMethod]
    public void TestGlobalDropItemBox() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseGlobalDropItemBox()) {
            continue;
        }
    }

    [TestMethod]
    public void TestGlobalDropItemSet() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseGlobalDropItemSet()) {
            continue;
        }
    }

    [TestMethod]
    public void TestIndividualItemDrop() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseIndividualItemDrop()) {
            continue;
        }
    }

    [TestMethod]
    public void TestIndividualItemDropKeepsRowsSharingItemId() {
        Filter.Load(TestUtils.XmlReader, Locale.NA.ToString(), "Live");
        var parser = new ServerTableParser(TestUtils.ServerReader);

        // Money Tree Mayhem tree: each group offers 250 and 1250 mesos of item 90000001 at equal weight.
        var box = parser.ParseIndividualItemDrop().Single(entry => entry.Id == 350000001).IndividualItemDrop;
        var group = box.group.Single(entry => entry.dropGroupID == 1);
        int[] counts = group.v.Where(item => item.itemID == 90000001).Select(item => item.minCount).Order().ToArray();

        CollectionAssert.AreEqual(new[] { 250, 1250 }, counts, $"Got [{string.Join(", ", counts)}]");
    }

    [TestMethod]
    public void TestRoom() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseRoom()) {
            continue;
        }
    }

    [TestMethod]
    public void TestRandomRoom() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseRoomRandom()) {
            continue;
        }
    }

    [TestMethod]
    public void TestSpawnNpc() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseSpawnNpc()) {
            continue;
        }
    }

    [TestMethod]
    public void TestGroupSpawn() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseGroupSpawn()) {
            continue;
        }
    }

    [TestMethod]
    public void TestShadowExpeditionDrop() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        List<ShadowExpeditionDrop> drops = parser.ParseShadowExpeditionDrop().ToList();
        Assert.AreEqual(102, drops.Count);

        // <shadowExpeditionDrop step="1" class="1" dropBoxId="920001001" />
        Assert.AreEqual(1, drops[0].step);
        Assert.AreEqual(1, drops[0].@class);
        CollectionAssert.AreEqual(new[] { 920001001 }, drops[0].dropBoxId);

        // <shadowExpeditionDrop step="1" class="3" dropBoxId="920001002,920003001" />
        Assert.AreEqual(1, drops[1].step);
        Assert.AreEqual(3, drops[1].@class);
        CollectionAssert.AreEqual(new[] { 920001002, 920003001 }, drops[1].dropBoxId);

        // <shadowExpeditionDrop step="34" class="6" dropBoxId="920001002,920006034,920000034,820000034" />
        ShadowExpeditionDrop last = drops[^1];
        Assert.AreEqual(34, last.step);
        Assert.AreEqual(6, last.@class);
        CollectionAssert.AreEqual(new[] { 920001002, 920006034, 920000034, 820000034 }, last.dropBoxId);
    }

    [TestMethod]
    public void TestAdditionalEffectGroup() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        Dictionary<int, AdditionalEffectGroup> groups = parser.ParseAdditionalEffectGroup()
            .ToDictionary(entry => entry.Id, entry => entry.Group);
        CollectionAssert.AreEquivalent(new[] { 1, 101, 999 }, groups.Keys.ToArray());
        Assert.AreEqual(9, groups[1].value.Count);
        Assert.AreEqual(7, groups[101].value.Count);
        Assert.AreEqual(1, groups[999].value.Count);

        // group 101, first row: <value effectId="60125001,60125002" effectLevel="1,1" />
        CollectionAssert.AreEqual(new[] { 60125001, 60125002 }, groups[101].value[0].effectId);
        CollectionAssert.AreEqual(new short[] { 1, 1 }, groups[101].value[0].effectLevel);

        // group 1, fourth row: <value effectId="60128001" effectLevel="2" />
        CollectionAssert.AreEqual(new[] { 60128001 }, groups[1].value[3].effectId);
        CollectionAssert.AreEqual(new short[] { 2 }, groups[1].value[3].effectLevel);
    }

    [TestMethod]
    public void TestGlobalEquipmentRankProbability() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        Filter.Load(TestUtils.XmlReader, "NA", "Live");
        Dictionary<(int, int, int), GlobalEquipmentRankProbability> na = parser.ParseGlobalEquipmentRankProbability()
            .ToDictionary(row => (row.npcRank, row.npcLevel, row.assistCondition));
        Filter.Load(TestUtils.XmlReader, "KR", "Live");
        Dictionary<(int, int, int), GlobalEquipmentRankProbability> kr = parser.ParseGlobalEquipmentRankProbability()
            .ToDictionary(row => (row.npcRank, row.npcLevel, row.assistCondition));
        Filter.Load(TestUtils.XmlReader, "CN", "Live");
        Dictionary<(int, int, int), GlobalEquipmentRankProbability> cn = parser.ParseGlobalEquipmentRankProbability()
            .ToDictionary(row => (row.npcRank, row.npcLevel, row.assistCondition));

        // 18 npcRanks x levels 1-99 x assistCondition 0/1. The KR and CN rows replace rows rather than add them.
        Assert.AreEqual(18 * 99 * 2, na.Count);
        Assert.AreEqual(18 * 99 * 2, kr.Count);
        Assert.AreEqual(18 * 99 * 2, cn.Count);

        // line 41: npcRank="1" npcLevel="20" assistCondition="0" Rare="16.5" Elite="" Excellent="" Legendary=""
        AssertRow(na[(1, 20, 0)], 16.5f, 0f, 0f, 0f);

        // line 437: npcRank="4" npcLevel="20" assistCondition="0" Rare="80" Elite="20", not its KR or CN override
        AssertRow(na[(4, 20, 0)], 80f, 20f, 0f, 0f);
        // line 635: the same key with locale="KR": Rare="100" Elite="0" Excellent="0"
        AssertRow(kr[(4, 20, 0)], 100f, 0f, 0f, 0f);
        // line 833: the same key with locale="CN": Rare="16.5"
        AssertRow(cn[(4, 20, 0)], 16.5f, 0f, 0f, 0f);
        // lines 488 and 686: npcRank="4" npcLevel="45" assistCondition="1", NA then KR
        AssertRow(na[(4, 45, 1)], 80f, 20f, 0f, 0f);
        AssertRow(kr[(4, 45, 1)], 0f, 50f, 50f, 0f);
        // KR overrides only npcRank 4.
        AssertRow(kr[(1, 20, 0)], 16.5f, 0f, 0f, 0f);

        // line 1013: npcRank="6" npcLevel="11" assistCondition="0" Rare="16" Elite="83.99999" Excellent="1E-05" Legendary="0"
        AssertRow(na[(6, 11, 0)], 16f, 83.99999f, 1E-05f, 0f);
        // lines 1051 and 1052: assistCondition 0 and 1 differ for npcRank="6" npcLevel="30"
        AssertRow(na[(6, 30, 0)], 0f, 99.99999f, 1E-05f, 0f);
        AssertRow(na[(6, 30, 1)], 0f, 0f, 100f, 0f);

        // line 1229: npcRank="7" npcLevel="20" assistCondition="0" Rare="16.52" Elite="0.00826446280991736" Excellent="0.000208"
        AssertRow(na[(7, 20, 0)], 16.52f, 0.00826446280991736f, 0.000208f, 0f);
        // line 1873: npcRank="90" npcLevel="45" assistCondition="0" Rare="93.8999" Elite="6" Excellent="0.1" Legendary="0.0001"
        AssertRow(na[(90, 45, 0)], 93.8999f, 6f, 0.1f, 0.0001f);
        // line 3962, the last row: npcRank="920" npcLevel="99" assistCondition="1" Excellent="100"
        AssertRow(na[(920, 99, 1)], 0f, 0f, 100f, 0f);
    }

    private static void AssertRow(GlobalEquipmentRankProbability row, float rare, float elite, float excellent, float legendary) {
        Assert.AreEqual(rare, row.Rare);
        Assert.AreEqual(elite, row.Elite);
        Assert.AreEqual(excellent, row.Excellent);
        Assert.AreEqual(legendary, row.Legendary);
    }

    [TestMethod]
    public void TestSpawnInteractObject() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseSpawnInteractObject()) {
            continue;
        }
    }

    [TestMethod]
    public void TestSpawnGroup() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseSpawnGroup()) {
            continue;
        }
    }

    [TestMethod]
    public void TestFish() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseFish()) {
            continue;
        }
    }

    [TestMethod]
    public void TestFishBox() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseGlobalFishBox()) {
            continue;
        }

        foreach ((_, _) in parser.ParseIndividualFishBox()) {
            continue;
        }
    }

    [TestMethod]
    public void TestFishingSpot() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseFishingSpot()) {
            continue;
        }
    }

    [TestMethod]
    public void TestFishLure() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _, _) in parser.ParseFishLure()) {
            continue;
        }
    }

    [TestMethod]
    public void TestAdventureIdExp() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseAdventureIdExp()) {
            continue;
        }
    }

    [TestMethod]
    public void TestMonsterExp() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseMonsterExp()) {
            continue;
        }
    }

    [TestMethod]
    public void TestExpControl() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseExpControl()) {
            continue;
        }
    }

    [TestMethod]
    public void TestAdventureExp() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseAdventureExp()) {
            continue;
        }
    }

    [TestMethod]
    public void TestTimeEventData() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseTimeEventData()) {
            continue;
        }
    }

    [TestMethod]
    public void TestOxQuiz() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseOxQuiz()) {
            continue;
        }
    }

    [TestMethod]
    public void TestGameEvent() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseGameEvent()) {
            continue;
        }
    }

    [TestMethod]
    public void TestUnlimitedEnchantOption() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseUnlimitedEnchantOption()) {
            continue;
        }
    }

    [TestMethod]
    public void TestItemMergeOption() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        var options = parser.ParseItemMergeOption().ToDictionary(entry => entry.Id, entry => entry.MergeOption);

        // 37030001 addresses its slots by partLimit="13,14,15,16,17" and carries no part.
        var chaos = options[37030001].slot.Single();
        CollectionAssert.AreEqual(new[] { 13, 14, 15, 16, 17 }, chaos.partLimit);
    }

    [TestMethod]
    public void TestEnchantOption() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseEnchantOption()) {
            continue;
        }
    }

    [TestMethod]
    public void TestMeretShop() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopMeret()) {
            continue;
        }
    }

    [TestMethod]
    public void TestMeretShopCustom() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseShopMeretCustom()) {
            continue;
        }
    }

    [TestMethod]
    public void TestItemOptionProbability() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseItemOptionProbability()) {
            continue;
        }
    }

    [TestMethod]
    public void TestItemOptionVariation() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseItemOptionVariation()) {
            continue;
        }
    }

    [TestMethod]
    public void TestItemOptionRandom() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseItemOptionRandom()) {
            continue;
        }
    }

    [TestMethod]
    public void TestConstants() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseConstants()) {
            continue;
        }
    }

    [TestMethod]
    public void TestNpcStatFactorByPlayerCount() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach (NpcStatFactorByPlayerCount _ in parser.ParseNpcStatFactorByPlayerCount()) {
            continue;
        }
    }

    [TestMethod]
    public void TestNpcStatFactorByLevel() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach (NpcStatFactorByLevel _ in parser.ParseNpcStatFactorByLevel()) {
            continue;
        }
    }

    [TestMethod]
    public void TestMaidGradeInfo() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseMaidGradeInfo()) {
            continue;
        }
    }

    [TestMethod]
    public void TestMaidRecipe() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        foreach ((_, _) in parser.ParseMaidRecipe()) {
            continue;
        }
    }

    [TestMethod]
    public void TestDefaultCharacterInfo() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        Dictionary<Gender, DefaultCharacterInfo> infos = parser.ParseDefaultCharacterInfo()
            .ToDictionary(entry => entry.Gender, entry => entry.Info);

        CollectionAssert.AreEquivalent(new[] { Gender.Male, Gender.Female }, infos.Keys.ToArray());

        foreach (DefaultCharacterInfo info in infos.Values) {
            Assert.IsTrue(info.skin.colorPaletteID > 0);
            // The client needs a default for every gender-locked appearance slot.
            CollectionAssert.AreEquivalent(new[] { "HR", "FA", "FD", "ER" },
                info.items.item.Select(item => item.slotHint).ToArray());
            Assert.IsTrue(info.items.item.All(item => item.id > 0));
        }

        // Slots with no palette override keep the sentinel rather than falling back to swatch 0.
        Assert.IsTrue(infos.Values
            .SelectMany(info => info.items.item)
            .Any(item => item.colorSN == -1));

        DefaultCharacterInfo.Item hair = infos[Gender.Female].items.item.First(item => item.slotHint == "HR");
        Assert.AreEqual(2, hair.controls.control.Count);
        Assert.AreNotEqual(0f, hair.controls.control[0].scale);
        Assert.AreNotEqual(Vector3.Zero, hair.controls.control[0].position);
        Assert.AreNotEqual(Vector3.Zero, hair.controls.control[0].rotation);
    }

    [TestMethod]
    public void TestDungeonScaleStat() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        Dictionary<int, DungeonScaleStat> scaleStats = parser.ParseDungeonScaleStat()
            .ToDictionary(entry => entry.Id, entry => entry.ScaleStat);

        // Retail row: <DungeonScaleStat dungeonScaleStatID="6001" scaleStatRate="8.0" scaleBaseTap="1911810"
        // scaleBaseDef="2552" scaleBaseSpaRate="0.35" />
        DungeonScaleStat row = scaleStats[6001];
        Assert.AreEqual(8.0f, row.scaleStatRate);
        Assert.AreEqual(1911810L, row.scaleBaseTap);
        Assert.AreEqual(2552L, row.scaleBaseDef);
        Assert.AreEqual(0.35f, row.scaleBaseSpaRate);
    }

    [TestMethod]
    public void TestDungeonScoreBonus() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        Dictionary<int, IReadOnlyList<DungeonScoreBonus>> bonuses = parser.ParseDungeonScoreBonus()
            .ToDictionary(entry => entry.BonusId, entry => entry.Rows);

        // Retail: bonusId 2 is one row, <scoreBonus bonusId="2" requireScore="30000" itemId="0" count="100000" />.
        DungeonScoreBonus pipi = bonuses[2].Single();
        Assert.AreEqual(30000, pipi.requireScore);
        Assert.AreEqual(0, pipi.itemId);
        Assert.AreEqual(100000, pipi.count);

        // Retail: bonusId 1 has 23 rows in file order, from requireScore 100 to 7900.
        IReadOnlyList<DungeonScoreBonus> vip = bonuses[1];
        Assert.AreEqual(23, vip.Count);
        Assert.AreEqual(100, vip[0].requireScore);
        Assert.AreEqual(7500, vip[0].count);
        Assert.AreEqual(7900, vip[^1].requireScore);
    }

    [TestMethod]
    public void TestItemSocketScroll() {
        var parser = new ServerTableParser(TestUtils.ServerReader);

        var scrolls = parser.ParseItemSocketScroll().ToDictionary(entry => entry.Id, entry => entry.Scroll);

        // Retail: <scroll id="10000003" type="1" usePart="1" minLv="50" maxLv="50" slot="12" rank="4" successProb="3000" openCount="3" />
        var earring = scrolls[10000003];
        Assert.AreEqual(3000, earring.successProb);
        Assert.AreEqual(3, earring.openCount);
        CollectionAssert.AreEqual(new[] { 12 }, earring.slot);
        Assert.AreEqual(0, earring.tradableCountDeduction);

        // Retail: <scroll id="10000036" type="1" usePart="1" minLv="70" maxLv="70" slot="12, 19, 20" rank="6" successProb="5000" openCount="2" tradableCountDeduction="1" />
        var accessory = scrolls[10000036];
        Assert.AreEqual(5000, accessory.successProb);
        Assert.AreEqual(2, accessory.openCount);
        CollectionAssert.AreEqual(new[] { 12, 19, 20 }, accessory.slot);
        Assert.AreEqual(1, accessory.tradableCountDeduction);
    }
}
