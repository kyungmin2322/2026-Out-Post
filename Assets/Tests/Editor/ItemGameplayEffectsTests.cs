using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ItemGameplayEffectsTests
{
    private GameObject player;
    private PlayerModel model;
    private PlayerPresenter presenter;
    private StatusEffectModel effects;
    private HotbarModel hotbar;

    [SetUp]
    public void SetUp()
    {
        // Wire the existing MVP components without starting scene/input/nav systems.
        player = new GameObject("Item effects test");
        player.SetActive(false);
        model = player.AddComponent<PlayerModel>();
        effects = player.AddComponent<StatusEffectModel>();
        hotbar = player.AddComponent<HotbarModel>();
        hotbar.Initialize(2);
        var hotbarPresenter = player.AddComponent<HotbarPresenter>();
        presenter = player.AddComponent<PlayerPresenter>();
        SetField(hotbarPresenter, "hotbarModel", hotbar);
        SetField(presenter, "playerModel", model);
        SetField(presenter, "statusEffectModel", effects);
        SetField(presenter, "hotbarPresenter", hotbarPresenter);
        SetField(effects, "playerPresenter", presenter);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(player);

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private static ItemData Item(string relativePath)
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Item/" + relativePath + ".asset");
        Assert.IsNotNull(item);
        return item;
    }

    private bool Eat(ItemData item) => (bool)typeof(PlayerPresenter)
        .GetMethod("TryConsumeHeldItem", BindingFlags.Instance | BindingFlags.NonPublic)
        .Invoke(presenter, new object[] { item });

    [Test]
    public void WoodenSwordAndArmorApplyTheirExistingBonuses()
    {
        var sword = Item("Weapons/WoodSword");
        Assert.AreEqual(20, model.GetAttackDamage(sword));
        var armor = Item("Clothes/WoodArmor");
        model.AddEquipmentStats(armor);
        Assert.AreEqual(110, model.MaxHp);
        Assert.AreEqual(5, model.DefensePower);
        model.RemoveEquipmentStats(armor);
        Assert.AreEqual(100, model.MaxHp);
        Assert.AreEqual(0, model.DefensePower);
    }

    [Test]
    public void TradeEquipmentStacksAndUnequipsWithoutChangingPermanentLevels()
    {
        var hat = Item("Clothes/MushroomHat");
        var necklace = Item("Clothes/MushroomNeacklace");
        model.UpgradeAttack();
        model.AddEquipmentStats(hat);
        model.AddEquipmentStats(necklace);
        Assert.AreEqual(120, model.MaxHp);
        Assert.AreEqual(120, model.MaxMp);
        Assert.AreEqual(16, model.AttackPower);
        Assert.AreEqual(2, model.DefensePower);
        Assert.AreEqual(5.4f, model.MoveSpeed, 0.0001f);
        Assert.AreEqual(1, model.AttackUpgradeLevel);
        Assert.AreEqual(0, model.HpUpgradeLevel);
        model.LoadSavedHealth(120);
        model.LoadSavedMp(120);
        model.RemoveEquipmentStats(hat);
        model.RemoveEquipmentStats(necklace);
        Assert.AreEqual(100, model.CurrentHp);
        Assert.AreEqual(100, model.CurrentMp);
        Assert.AreEqual(12, model.AttackPower);
        Assert.AreEqual(0, model.DefensePower);
        Assert.AreEqual(5f, model.MoveSpeed, 0.0001f);
        Assert.AreEqual(1, model.AttackUpgradeLevel);
    }

    [Test]
    public void RecoveryFoodConsumesOneAndClampsHealthAndMana()
    {
        var food = Item("PotatoBread");
        hotbar.SetItem(0, new ItemStack(food, 2));
        model.LoadSavedHealth(70);
        model.LoadSavedMp(85);
        Assert.IsTrue(Eat(food));
        Assert.AreEqual(90, model.CurrentHp);
        Assert.AreEqual(100, model.CurrentMp);
        Assert.AreEqual(1, hotbar.GetSelectedItem().amount);
        Assert.IsTrue(Eat(food));
        Assert.AreEqual(100, model.CurrentHp);
        Assert.IsNull(hotbar.GetSelectedItem());
        Assert.IsFalse(Eat(food));
    }

    [Test]
    public void AttackFoodIncludesHeldSwordRefreshesWithoutStackingAndExpires()
    {
        var food = Item("CarrotBread");
        var sword = Item("Weapons/WoodSword");
        hotbar.SetItem(0, new ItemStack(food, 2));
        Assert.IsTrue(Eat(food));
        Assert.AreEqual(24, model.GetAttackDamage(sword));
        effects.ActiveEffects[0].DecreaseDuration(5f);
        Assert.IsTrue(Eat(food));
        Assert.AreEqual(1, effects.ActiveEffects.Count);
        Assert.AreEqual(10f, effects.ActiveEffects[0].Duration);
        Assert.AreEqual(24, model.GetAttackDamage(sword));
        effects.ActiveEffects[0].DecreaseDuration(10f);
        typeof(StatusEffectModel).GetMethod("UpdateEffectDuration",
            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(effects, null);
        Assert.AreEqual(0, effects.ActiveEffects.Count);
        Assert.AreEqual(20, model.GetAttackDamage(sword));
    }

    [Test]
    public void DefenseFoodTracksEquipmentChangesAndRemovesCleanly()
    {
        var food = Item("CPSoup");
        var armor = Item("Clothes/WoodArmor");
        model.AddEquipmentStats(armor);
        hotbar.SetItem(0, new ItemStack(food, 1));
        Assert.IsTrue(Eat(food));
        Assert.AreEqual(6, model.DefensePower);
        model.RemoveEquipmentStats(armor);
        Assert.AreEqual(0, model.DefensePower);
        model.AddEquipmentStats(armor);
        Assert.AreEqual(6, model.DefensePower);
        effects.RemoveEffect(StatusEffectType.DefenseUp);
        Assert.AreEqual(5, model.DefensePower);
    }

    [Test]
    public void DeadPlayerCannotConsumeAndSeedsAreNotEdible()
    {
        var food = Item("PotatoBread");
        hotbar.SetItem(0, new ItemStack(food, 1));
        model.LoadSavedHealth(0);
        Assert.IsFalse(Eat(food));
        Assert.AreEqual(1, hotbar.GetSelectedItem().amount);
        Assert.IsFalse(Item("PotatoSeed").HasUseEffect);
        Assert.IsFalse(Item("Potato").HasUseEffect);
    }
}
