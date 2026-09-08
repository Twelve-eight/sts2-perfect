using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Security.Permissions;
using System.Threading.Tasks;
using ActsFromThePast.Powers;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Patches.Localization;
using BaseLib.Utils;
using Godot;
using Godot.Bridge;
using Godot.NativeInterop;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Perfect.PerfectCode;
using Perfect.PerfectCode.Enchantments;
using Perfect.PerfectCode.Extensions;

[assembly: CompilationRelaxations(8)]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: Debuggable(DebuggableAttribute.DebuggingModes.Default | DebuggableAttribute.DebuggingModes.DisableOptimizations | DebuggableAttribute.DebuggingModes.IgnoreSymbolStoreSequencePoints | DebuggableAttribute.DebuggingModes.EnableEditAndContinue)]
[assembly: TargetFramework(".NETCoreApp,Version=v9.0", FrameworkDisplayName = ".NET 9.0")]
[assembly: IgnoresAccessChecksTo("ActsFromThePast")]
[assembly: IgnoresAccessChecksTo("sts2")]
[assembly: AssemblyCompany("Perfect")]
[assembly: AssemblyConfiguration("Debug")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0+537ed485630b53b1a127b14acda464fccfc79d18")]
[assembly: AssemblyProduct("Perfect")]
[assembly: AssemblyTitle("Perfect")]
[assembly: AssemblyHasScripts(new Type[] { typeof(MainFile) })]
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
[assembly: AssemblyVersion("1.0.0.0")]
[module: UnverifiableCode]
[module: RefSafetyRules(11)]
[Pool(typeof(ColorlessCardPool))]
public abstract class PerfectCard : CustomCardModel
{
	public override string CustomPortraitPath => (StringExtensions.RemovePrefix(((AbstractModel)this).Id.Entry).ToLowerInvariant() + ".png").BigCardImagePath();

	public override string PortraitPath => (StringExtensions.RemovePrefix(((AbstractModel)this).Id.Entry).ToLowerInvariant() + ".png").CardImagePath();

	protected PerfectCard(int cost, CardType type, CardRarity rarity, TargetType target)
		: base(cost, type, rarity, target, true, true)
	{
	}//IL_0002: Unknown result type (might be due to invalid IL or missing references)
	//IL_0003: Unknown result type (might be due to invalid IL or missing references)
	//IL_0004: Unknown result type (might be due to invalid IL or missing references)

}
namespace Perfect.PerfectCode
{
	[ModInitializer("Initialize")]
	[ScriptPath("res://PerfectCode/MainFile.cs")]
	public class MainFile : Node
	{
		public class MethodName : MethodName
		{
			public static readonly StringName Initialize = StringName.op_Implicit("Initialize");
		}

		public class PropertyName : PropertyName
		{
		}

		public class SignalName : SignalName
		{
		}

		public const string ModId = "Perfect";

		public const string ResPath = "res://Perfect";

		public static Logger Log { get; } = new Logger("Perfect", (LogType)0);

		public static void Initialize()
		{
			//IL_001d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0023: Expected O, but got Unknown
			SimpleLoc.EnableSimpleLoc("Perfect");
			ScriptManagerBridge.LookupScriptsInAssembly(Assembly.GetExecutingAssembly());
			try
			{
				Harmony val = new Harmony("Perfect");
				val.PatchAll(Assembly.GetExecutingAssembly());
				Log.Info("[Perfect] TimeWarp player-owned patch applied.", 1);
			}
			catch (Exception ex)
			{
				Log.Error("[Perfect] Harmony patch failed (AFTP absent?): " + ex.Message, 1);
			}
			Log.Info("[Perfect] initialized - one card, perfectly.", 1);
		}

		[EditorBrowsable(EditorBrowsableState.Never)]
		internal static List<MethodInfo> GetGodotMethodList()
		{
			//IL_0024: Unknown result type (might be due to invalid IL or missing references)
			//IL_002e: Unknown result type (might be due to invalid IL or missing references)
			List<MethodInfo> list = new List<MethodInfo>(1);
			list.Add(new MethodInfo(MethodName.Initialize, new PropertyInfo((Type)0, StringName.op_Implicit(""), (PropertyHint)0, "", (PropertyUsageFlags)6, false), (MethodFlags)33, (List<PropertyInfo>)null, (List<Variant>)null));
			return list;
		}

		[EditorBrowsable(EditorBrowsableState.Never)]
		protected override bool InvokeGodotClassMethod(in godot_string_name method, NativeVariantPtrArgs args, out godot_variant ret)
		{
			//IL_0033: Unknown result type (might be due to invalid IL or missing references)
			//IL_0027: Unknown result type (might be due to invalid IL or missing references)
			if ((ref method) == MethodName.Initialize && ((NativeVariantPtrArgs)(ref args)).Count == 0)
			{
				Initialize();
				ret = default(godot_variant);
				return true;
			}
			return ((Node)this).InvokeGodotClassMethod(ref method, args, ref ret);
		}

		[EditorBrowsable(EditorBrowsableState.Never)]
		internal static bool InvokeGodotClassStaticMethod(in godot_string_name method, NativeVariantPtrArgs args, out godot_variant ret)
		{
			//IL_0032: Unknown result type (might be due to invalid IL or missing references)
			//IL_0027: Unknown result type (might be due to invalid IL or missing references)
			if ((ref method) == MethodName.Initialize && ((NativeVariantPtrArgs)(ref args)).Count == 0)
			{
				Initialize();
				ret = default(godot_variant);
				return true;
			}
			ret = default(godot_variant);
			return false;
		}

		[EditorBrowsable(EditorBrowsableState.Never)]
		protected override bool HasGodotClassMethod(in godot_string_name method)
		{
			if ((ref method) == MethodName.Initialize)
			{
				return true;
			}
			return ((Node)this).HasGodotClassMethod(ref method);
		}

		[EditorBrowsable(EditorBrowsableState.Never)]
		protected override void SaveGodotObjectData(GodotSerializationInfo info)
		{
			((GodotObject)this).SaveGodotObjectData(info);
		}

		[EditorBrowsable(EditorBrowsableState.Never)]
		protected override void RestoreGodotObjectData(GodotSerializationInfo info)
		{
			((GodotObject)this).RestoreGodotObjectData(info);
		}
	}
}
namespace Perfect.PerfectCode.Patches
{
	[HarmonyPatch(typeof(TimeWarpPower), "AfterCardPlayed")]
	public static class TimeWarpPlayerOwnedPatch
	{
		private const int StrengthAmount = 2;

		private const string CardCountKey = "CardCount";

		private const string CountdownKey = "Countdown";

		public static bool Prefix(TimeWarpPower __instance, PlayerChoiceContext choiceContext)
		{
			if (!((PowerModel)__instance).Owner.IsPlayer)
			{
				return true;
			}
			DynamicVar val = ((PowerModel)__instance).DynamicVars["CardCount"];
			val.BaseValue += 1m;
			((PowerModel)__instance).InvokeDisplayAmountChanged();
			if (val.IntValue < ((PowerModel)__instance).DynamicVars["Countdown"].IntValue)
			{
				return false;
			}
			PlayerOwnedTrigger(__instance, choiceContext);
			return false;
		}

		private static void PlayerOwnedTrigger(TimeWarpPower power, PlayerChoiceContext choiceContext)
		{
			try
			{
				((PowerModel)power).DynamicVars["CardCount"].BaseValue = 0m;
				((PowerModel)power).InvokeDisplayAmountChanged();
				((PowerModel)power).Flash();
				foreach (Player player in ((PowerModel)power).Owner.CombatState.Players)
				{
					PlayerCmd.EndTurn(player, false, (Func<Task>)null);
				}
				PowerCmd.Apply<StrengthPower>(choiceContext, ((PowerModel)power).Owner, 2m, ((PowerModel)power).Owner, (CardModel)null, false).GetAwaiter().GetResult();
			}
			catch (Exception value)
			{
				MainFile.Log.Error($"[Perfect] TimeWarp player-owned trigger failed: {value}", 1);
			}
		}
	}
}
namespace Perfect.PerfectCode.Extensions
{
	public static class StringExtensions
	{
		public static string CardImagePath(this string path)
		{
			path = Path.Join("res://Perfect", "images", "card_portraits", path);
			if (ResourceLoader.Exists(path, ""))
			{
				return path;
			}
			MainFile.Log.Info("Could not find card image path: " + path, 1);
			return Path.Join("res://Perfect", "images", "card_portraits", "card.png");
		}

		public static string BigCardImagePath(this string path)
		{
			<>y__InlineArray5<string> buffer = default(<>y__InlineArray5<string>);
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer, 0) = "res://Perfect";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer, 1) = "images";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer, 2) = "card_portraits";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer, 3) = "big";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer, 4) = path;
			path = Path.Join(global::<PrivateImplementationDetails>.InlineArrayAsReadOnlySpan<<>y__InlineArray5<string>, string>(in buffer, 5));
			if (ResourceLoader.Exists(path, ""))
			{
				return path;
			}
			MainFile.Log.Info("Could not find big card image path: " + path, 1);
			<>y__InlineArray5<string> buffer2 = default(<>y__InlineArray5<string>);
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer2, 0) = "res://Perfect";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer2, 1) = "images";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer2, 2) = "card_portraits";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer2, 3) = "big";
			global::<PrivateImplementationDetails>.InlineArrayElementRef<<>y__InlineArray5<string>, string>(ref buffer2, 4) = "card.png";
			return Path.Join(global::<PrivateImplementationDetails>.InlineArrayAsReadOnlySpan<<>y__InlineArray5<string>, string>(in buffer2, 5));
		}

		public static string EnchantmentImagePath(this string path)
		{
			path = Path.Join("res://Perfect", "images", "enchantments", path);
			if (ResourceLoader.Exists(path, ""))
			{
				return path;
			}
			return "res://images/enchantments/missing_enchantment.png";
		}
	}
}
namespace Perfect.PerfectCode.Enchantments
{
	public class PerfectEnchantment : CustomEnchantmentModel
	{
		protected override string? CustomIconPath => (StringExtensions.RemovePrefix(((AbstractModel)this).Id.Entry).ToLowerInvariant() + ".png").EnchantmentImagePath();
	}
}
namespace Perfect.PerfectCode.Cards
{
	public class Perfect : PerfectCard
	{
		public const int BaseDamage = 6;

		public const int BaseBlock = 6;

		public const int PerLevelDamage = 2;

		public const int PerLevelBlock = 2;

		public const int PerAttackBonus = 2;

		public const int PerSkillBonus = 2;

		public const int GrowPerPlay = 5;

		public const int GoldAmount = 50;

		private static readonly Type[] DebuffRoster = new Type[5]
		{
			typeof(PoisonPower),
			typeof(FrailPower),
			typeof(NoBlockPower),
			typeof(ShrinkPower),
			typeof(ConstrictPower)
		};

		private const int DonorCount = 5;

		private const int MaxFeatureLines = 12;

		protected override IEnumerable<DynamicVar> CanonicalVars
		{
			get
			{
				//IL_0076: Unknown result type (might be due to invalid IL or missing references)
				//IL_0080: Expected O, but got Unknown
				List<DynamicVar> list = new List<DynamicVar>();
				list.AddRange(CustomCardModel.MakeCalculatedDamage("PerfectDamage", 6, (Func<CardModel, Creature, decimal>)((CardModel card, Creature? _) => DeckAttackBonus(card) + card.DynamicVars["RampBonus"].BaseValue), 1, (ValueProp)8));
				list.AddRange(CustomCardModel.MakeCalculatedBlock("PerfectBlock", 6, (Func<CardModel, Creature, decimal>)((CardModel card, Creature? _) => DeckSkillBonus(card) + card.DynamicVars["RampBonus"].BaseValue), 1, (ValueProp)8));
				list.Add((DynamicVar)new IntVar("RampBonus", 0m));
				return new <>z__ReadOnlyList<DynamicVar>(list);
			}
		}

		public override IEnumerable<CardKeyword> CanonicalKeywords => new <>z__ReadOnlySingleElementList<CardKeyword>((CardKeyword)7);

		protected override HashSet<CardTag> CanonicalTags => new HashSet<CardTag>
		{
			(CardTag)1,
			(CardTag)2
		};

		private CalculatedDamageVar DamageVar
		{
			get
			{
				DynamicVar obj = ((CardModel)this).DynamicVars["PerfectDamage"];
				return (CalculatedDamageVar)(object)(((obj is CalculatedDamageVar) ? obj : null) ?? throw new InvalidOperationException("Perfect card is missing its PerfectDamage var."));
			}
		}

		private CalculatedBlockVar BlockVar
		{
			get
			{
				DynamicVar obj = ((CardModel)this).DynamicVars["PerfectBlock"];
				return (CalculatedBlockVar)(object)(((obj is CalculatedBlockVar) ? obj : null) ?? throw new InvalidOperationException("Perfect card is missing its PerfectBlock var."));
			}
		}

		public Perfect()
			: base(2, (CardType)1, (CardRarity)3, (TargetType)2)
		{
		}

		private static decimal DeckAttackBonus(CardModel card)
		{
			Player owner = card.Owner;
			int? obj;
			if (owner == null)
			{
				obj = null;
			}
			else
			{
				PlayerCombatState playerCombatState = owner.PlayerCombatState;
				obj = ((playerCombatState != null) ? new int?(playerCombatState.AllCards.Count((CardModel c) => c != card && (int)c.Type == 1)) : ((int?)null)) * 2;
			}
			return ((decimal?)obj) ?? 0m;
		}

		private static decimal DeckSkillBonus(CardModel card)
		{
			Player owner = card.Owner;
			int? obj;
			if (owner == null)
			{
				obj = null;
			}
			else
			{
				PlayerCombatState playerCombatState = owner.PlayerCombatState;
				obj = ((playerCombatState != null) ? new int?(playerCombatState.AllCards.Count((CardModel c) => c != card && (int)c.Type == 2)) : ((int?)null)) * 2;
			}
			return ((decimal?)obj) ?? 0m;
		}

		public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
		{
			modifiedCost = originalCost;
			if ((object)card != this || !((CardModel)this).Keywords.Contains((CardKeyword)2))
			{
				return false;
			}
			modifiedCost = default(decimal);
			return true;
		}

		protected override void OnUpgrade()
		{
			((CardModel)this).DynamicVars["PerfectDamageBase"].UpgradeValueBy(2m);
			((CardModel)this).DynamicVars["PerfectBlockBase"].UpgradeValueBy(2m);
			if (((CardModel)this).CurrentUpgradeLevel == 1)
			{
				((CardModel)this).AddKeyword((CardKeyword)3);
			}
		}

		public override void AfterCreated()
		{
			((CardModel)this).AfterCreated();
			if (((CardModel)this).Enchantment == null)
			{
				CardCmd.Enchant<PerfectEnchantment>((CardModel)(object)this, 1m);
			}
		}

		protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay play)
		{
			await DamageCmd.Attack(DamageVar).FromCard((CardModel)(object)this, play).Targeting(play.Target)
				.WithHitFx("vfx/vfx_attack_slash", (string)null, "slash_attack.mp3")
				.Execute(choiceContext);
			await CommonActions.CardBlock((CardModel)(object)this, (DynamicVar)(object)BlockVar, play, false);
			await TriggerPowerCards(choiceContext);
			for (int lvl = 2; lvl <= ((CardModel)this).CurrentUpgradeLevel; lvl++)
			{
				if ((lvl - 2) % 5 == 2)
				{
					await StealLatestBuff(choiceContext, play.Target);
				}
			}
			for (int i = 2; i <= ((CardModel)this).CurrentUpgradeLevel; i++)
			{
				int slot = (i - 2) % 5;
				int cycle = (i - 2) / 5;
				switch (slot)
				{
				case 0:
					await ApplyDebuffSlot(choiceContext, play.Target, cycle);
					break;
				case 1:
				{
					await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, ((CardModel)this).Owner.Creature, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
					DynamicVar obj = ((CardModel)this).DynamicVars["RampBonus"];
					obj.BaseValue += 5m;
					break;
				}
				case 3:
					await PlayerCmd.GainGold(50m, ((CardModel)this).Owner, false);
					break;
				case 4:
					if (cycle == 0)
					{
						await KillTransfer(choiceContext, play);
					}
					else
					{
						await ApplyDonorMechanic(choiceContext, play, (cycle - 1) % 5);
					}
					break;
				}
			}
		}

		private async Task TriggerPowerCards(PlayerChoiceContext choiceContext)
		{
			PlayerCombatState playerCombatState = ((CardModel)this).Owner.PlayerCombatState;
			List<CardModel> powers = ((playerCombatState != null) ? playerCombatState.AllCards.Where((CardModel c) => (object)c != this && (int)c.Type == 3 && !c.Keywords.Contains((CardKeyword)4)).ToList() : null);
			if (powers == null)
			{
				return;
			}
			foreach (CardModel powerCard in powers)
			{
				if (CombatManager.Instance.IsOverOrEnding)
				{
					return;
				}
				CardModel clone = powerCard.CreateCloneForPlayer(((CardModel)this).Owner);
				await CardCmd.AutoPlay(choiceContext, clone, (Creature)null, (AutoPlayType)1, false, true);
			}
		}

		private async Task ApplyDebuffSlot(PlayerChoiceContext choiceContext, Creature target, int cycle)
		{
			if (target == null || !target.IsAlive)
			{
				return;
			}
			if (cycle == 0)
			{
				await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				await PowerCmd.Apply<WeakPower>(choiceContext, target, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				return;
			}
			switch (DebuffRoster[(cycle - 1) % DebuffRoster.Length].Name)
			{
			case "PoisonPower":
				await PowerCmd.Apply<PoisonPower>(choiceContext, target, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				break;
			case "FrailPower":
				await PowerCmd.Apply<FrailPower>(choiceContext, target, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				break;
			case "NoBlockPower":
				await PowerCmd.Apply<NoBlockPower>(choiceContext, target, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				break;
			case "ShrinkPower":
				await PowerCmd.Apply<ShrinkPower>(choiceContext, target, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				break;
			case "ConstrictPower":
				await PowerCmd.Apply<ConstrictPower>(choiceContext, target, 1m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				break;
			default:
				throw new InvalidOperationException("Perfect DebuffRoster entry " + DebuffRoster[(cycle - 1) % DebuffRoster.Length].Name + " has no ApplyDebuffSlot case.");
			}
		}

		private async Task StealLatestBuff(PlayerChoiceContext choiceContext, Creature? target)
		{
			if (target == null || !target.IsAlive)
			{
				Logger log = MainFile.Log;
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(38, 1);
				defaultInterpolatedStringHandler.AppendLiteral("[Perfect] steal skipped: target alive=");
				defaultInterpolatedStringHandler.AppendFormatted((target != null) ? new bool?(target.IsAlive) : ((bool?)null));
				log.Info(defaultInterpolatedStringHandler.ToStringAndClear(), 1);
				return;
			}
			PowerModel latestBuff = ((IEnumerable<PowerModel>)target.Powers).LastOrDefault((Func<PowerModel, bool>)((PowerModel p) => (int)p.TypeForCurrentAmount == 1));
			if (latestBuff == null)
			{
				MainFile.Log.Info($"[Perfect] steal: no buff on {target.Name} (powers: {string.Join(",", target.Powers.Select((PowerModel p) => ((AbstractModel)p).Id.Entry + ":" + ((object)p.TypeForCurrentAmount/*cast due to .constrained prefix*/).ToString()))})", 1);
			}
			else
			{
				MainFile.Log.Info($"[Perfect] steal: taking {((AbstractModel)latestBuff).Id.Entry} x{latestBuff.Amount} from {target.Name}", 1);
				int amount = latestBuff.Amount;
				PowerModel clone = (PowerModel)((AbstractModel)latestBuff).ClonePreservingMutability();
				await PowerCmd.Remove(latestBuff);
				await PowerCmd.Apply(choiceContext, clone, ((CardModel)this).Owner.Creature, (decimal)amount, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
			}
		}

		private async Task KillTransfer(PlayerChoiceContext choiceContext, CardPlay play)
		{
			Creature target = play.Target;
			if (target != null && target.IsDead)
			{
				await HitOtherEnemies(choiceContext, play, play.Target);
			}
		}

		private async Task HitOtherEnemies(PlayerChoiceContext choiceContext, CardPlay play, Creature deadTarget)
		{
			ICombatState combatState = ((CardModel)this).CombatState;
			List<Creature> others = ((combatState != null) ? combatState.HittableEnemies.Where((Creature e) => e != deadTarget && e.IsAlive).ToList() : null);
			if (others == null || others.Count <= 0)
			{
				return;
			}
			foreach (Creature enemy in others)
			{
				if (CombatManager.Instance.IsOverOrEnding)
				{
					return;
				}
				await DamageCmd.Attack(DamageVar).FromCard((CardModel)(object)this, play).Targeting(enemy)
					.WithHitFx("vfx/vfx_attack_slash", (string)null, "slash_attack.mp3")
					.Execute(choiceContext);
			}
		}

		private async Task ApplyDonorMechanic(PlayerChoiceContext choiceContext, CardPlay play, int donor)
		{
			switch (donor)
			{
			case 0:
				await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, ((CardModel)this).Owner.Creature, 2m, ((CardModel)this).Owner.Creature, (CardModel)(object)this, false);
				break;
			case 1:
			{
				Creature target = play.Target;
				if (target != null && target.IsDead)
				{
					await PlayerCmd.GainEnergy(3m, ((CardModel)this).Owner);
				}
				break;
			}
			case 2:
			{
				Creature target = play.Target;
				if (target != null && target.IsDead)
				{
					await PlayerCmd.GainStars(5m, ((CardModel)this).Owner);
				}
				break;
			}
			case 3:
			{
				Creature target = play.Target;
				if (target != null && target.IsDead)
				{
					await PlayerCmd.GainGold(50m, ((CardModel)this).Owner, false);
				}
				break;
			}
			case 4:
			{
				Creature dead = play.Target;
				if (dead != null && dead.IsDead)
				{
					await HitOtherEnemies(choiceContext, play, dead);
				}
				break;
			}
			}
		}

		protected override CardLocation GetResultLocationForCardPlay()
		{
			//IL_0002: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Unknown result type (might be due to invalid IL or missing references)
			//IL_0011: Unknown result type (might be due to invalid IL or missing references)
			//IL_0012: Unknown result type (might be due to invalid IL or missing references)
			//IL_0018: Invalid comparison between Unknown and I4
			//IL_0033: Unknown result type (might be due to invalid IL or missing references)
			//IL_0034: Unknown result type (might be due to invalid IL or missing references)
			//IL_0025: Unknown result type (might be due to invalid IL or missing references)
			//IL_002d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0037: Unknown result type (might be due to invalid IL or missing references)
			CardLocation resultLocationForCardPlay = ((CardModel)this).GetResultLocationForCardPlay();
			if (((CardModel)this).CurrentUpgradeLevel >= 1 && (int)resultLocationForCardPlay.pileType == 3)
			{
				resultLocationForCardPlay.pileType = (PileType)1;
				resultLocationForCardPlay.position = (CardPilePosition)2;
			}
			return resultLocationForCardPlay;
		}

		protected override void AddExtraArgsToDescription(LocString description)
		{
			((CardModel)this).AddExtraArgsToDescription(description);
			description.Add("Features", DescribeFeatures());
		}

		private string DescribeFeatures()
		{
			bool flag = LocManager.Instance.Language == "zhs";
			List<string> list = new List<string>();
			int currentUpgradeLevel = ((CardModel)this).CurrentUpgradeLevel;
			if (currentUpgradeLevel >= 1)
			{
				list.Add(flag ? "[gold]固有[/gold]。打出后置于抽牌堆顶部。" : "[gold]Innate[/gold]. After playing, place on top of your draw pile.");
			}
			for (int i = 2; i <= currentUpgradeLevel; i++)
			{
				int num = (i - 2) % 5;
				int num2 = (i - 2) / 5;
				switch (num)
				{
				case 0:
				{
					if (num2 == 0)
					{
						list.Add(flag ? "施加 1 层[gold]易伤[/gold]和 1 层[gold]虚弱[/gold]。" : "Apply 1 [gold]Vulnerable[/gold] and 1 [gold]Weak[/gold].");
						break;
					}
					string text = DebuffName(DebuffRoster[(num2 - 1) % DebuffRoster.Length]);
					list.Add(flag ? ("施加 1 层[gold]" + text + "[/gold]。") : ("Apply 1 [gold]" + text + "[/gold]."));
					break;
				}
				case 1:
					list.Add(flag ? "下回合获得 1 点能量。本场战斗每次打出：伤害与格挡 +5。" : "Next turn, gain 1 Energy. Each play this combat: +5 damage and +5 Block.");
					break;
				case 2:
					list.Add(flag ? "移除目标的最近一个增益，转由你获得。" : "Remove the target's latest Buff and gain it yourself.");
					break;
				case 3:
					list.Add(flag ? "获得 50 金币。" : "Gain 50 gold.");
					break;
				case 4:
				{
					if (num2 == 0)
					{
						list.Add(flag ? "斩杀时，攻击传递至其余每个敌人。" : "On kill, the attack transfers to each other enemy.");
						break;
					}
					List<string> list2 = list;
					int num3 = donor(num2);
					if (1 == 0)
					{
					}
					string item = num3 switch
					{
						0 => flag ? "借用[gold]霸权[/gold]：下回合获得 2 点能量。" : "Borrowed [gold]Hegemony[/gold]: next turn, gain 2 Energy.", 
						1 => flag ? "借用[gold]裂地[/gold]：斩杀时获得 3 点能量。" : "Borrowed [gold]Sunder[/gold]: on kill, gain 3 Energy.", 
						2 => flag ? "借用[gold]击倒之拳[/gold]：斩杀时获得 5 颗星。" : "Borrowed [gold]Knockout Blow[/gold]: on kill, gain 5 Stars.", 
						3 => flag ? "借用[gold]贪婪之手[/gold]：斩杀时获得 50 金币。" : "Borrowed [gold]Hand of Greed[/gold]: on kill, gain 50 gold.", 
						4 => flag ? "借用[gold]回响斩[/gold]：斩杀时攻击其余所有敌人。" : "Borrowed [gold]Echoing Slash[/gold]: on kill, hit all other enemies.", 
						_ => "", 
					};
					if (1 == 0)
					{
					}
					list2.Add(item);
					break;
				}
				}
			}
			if (list.Count == 0)
			{
				return "";
			}
			List<string> list3 = list;
			if (list.Count > 12)
			{
				list3 = list.Take(12).ToList();
				int value = list.Count - 12;
				list3.Add(flag ? $"......以及另外 {value} 条特性。" : $"...and {value} more features.");
			}
			return "\n" + string.Join("\n", list3);
		}

		private static string DebuffName(Type t)
		{
			bool flag = LocManager.Instance.Language == "zhs";
			string name = t.Name;
			if (1 == 0)
			{
			}
			string result = name switch
			{
				"PoisonPower" => flag ? "中毒" : "Poison", 
				"FrailPower" => flag ? "脆弱" : "Frail", 
				"NoBlockPower" => flag ? "无法格挡" : "No Block", 
				"ShrinkPower" => flag ? "缩小" : "Shrink", 
				"ConstrictPower" => flag ? "紧缚" : "Constrict", 
				_ => t.Name.Replace("Power", ""), 
			};
			if (1 == 0)
			{
			}
			return result;
		}

		private int donor(int cycle)
		{
			return (cycle - 1) % 5;
		}
	}
}
namespace System.Runtime.CompilerServices
{
	[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
	internal sealed class IgnoresAccessChecksToAttribute : Attribute
	{
		internal IgnoresAccessChecksToAttribute(string assemblyName)
		{
		}
	}
}
[StructLayout(LayoutKind.Auto)]
[InlineArray(5)]
internal struct <>y__InlineArray5<T>
{
}
[CompilerGenerated]
internal sealed class <>z__ReadOnlyList<T> : IEnumerable, ICollection, IList, IEnumerable<T>, IReadOnlyCollection<T>, IReadOnlyList<T>, ICollection<T>, IList<T>
{
	int ICollection.Count => _items.Count;

	bool ICollection.IsSynchronized => false;

	object ICollection.SyncRoot => this;

	object? IList.this[int index]
	{
		get
		{
			return _items[index];
		}
		set
		{
			throw new NotSupportedException();
		}
	}

	bool IList.IsFixedSize => true;

	bool IList.IsReadOnly => true;

	int IReadOnlyCollection<T>.Count => _items.Count;

	T IReadOnlyList<T>.this[int index] => _items[index];

	int ICollection<T>.Count => _items.Count;

	bool ICollection<T>.IsReadOnly => true;

	T IList<T>.this[int index]
	{
		get
		{
			return _items[index];
		}
		set
		{
			throw new NotSupportedException();
		}
	}

	public <>z__ReadOnlyList(List<T> items)
	{
		_items = items;
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return ((IEnumerable)_items).GetEnumerator();
	}

	void ICollection.CopyTo(Array array, int index)
	{
		((ICollection)_items).CopyTo(array, index);
	}

	int IList.Add(object? value)
	{
		throw new NotSupportedException();
	}

	void IList.Clear()
	{
		throw new NotSupportedException();
	}

	bool IList.Contains(object? value)
	{
		return ((IList)_items).Contains(value);
	}

	int IList.IndexOf(object? value)
	{
		return ((IList)_items).IndexOf(value);
	}

	void IList.Insert(int index, object? value)
	{
		throw new NotSupportedException();
	}

	void IList.Remove(object? value)
	{
		throw new NotSupportedException();
	}

	void IList.RemoveAt(int index)
	{
		throw new NotSupportedException();
	}

	IEnumerator<T> IEnumerable<T>.GetEnumerator()
	{
		return ((IEnumerable<T>)_items).GetEnumerator();
	}

	void ICollection<T>.Add(T item)
	{
		throw new NotSupportedException();
	}

	void ICollection<T>.Clear()
	{
		throw new NotSupportedException();
	}

	bool ICollection<T>.Contains(T item)
	{
		return _items.Contains(item);
	}

	void ICollection<T>.CopyTo(T[] array, int arrayIndex)
	{
		_items.CopyTo(array, arrayIndex);
	}

	bool ICollection<T>.Remove(T item)
	{
		throw new NotSupportedException();
	}

	int IList<T>.IndexOf(T item)
	{
		return _items.IndexOf(item);
	}

	void IList<T>.Insert(int index, T item)
	{
		throw new NotSupportedException();
	}

	void IList<T>.RemoveAt(int index)
	{
		throw new NotSupportedException();
	}
}
[CompilerGenerated]
internal sealed class <>z__ReadOnlySingleElementList<T> : IEnumerable, ICollection, IList, IEnumerable<T>, IReadOnlyCollection<T>, IReadOnlyList<T>, ICollection<T>, IList<T>
{
	private sealed class Enumerator : IDisposable, IEnumerator, IEnumerator<T>
	{
		object IEnumerator.Current => _item;

		T IEnumerator<T>.Current => _item;

		public Enumerator(T item)
		{
			_item = item;
		}

		bool IEnumerator.MoveNext()
		{
			return !_moveNextCalled && (_moveNextCalled = true);
		}

		void IEnumerator.Reset()
		{
			_moveNextCalled = false;
		}

		void IDisposable.Dispose()
		{
		}
	}

	int ICollection.Count => 1;

	bool ICollection.IsSynchronized => false;

	object ICollection.SyncRoot => this;

	object? IList.this[int index]
	{
		get
		{
			if (index != 0)
			{
				throw new IndexOutOfRangeException();
			}
			return _item;
		}
		set
		{
			throw new NotSupportedException();
		}
	}

	bool IList.IsFixedSize => true;

	bool IList.IsReadOnly => true;

	int IReadOnlyCollection<T>.Count => 1;

	T IReadOnlyList<T>.this[int index]
	{
		get
		{
			if (index != 0)
			{
				throw new IndexOutOfRangeException();
			}
			return _item;
		}
	}

	int ICollection<T>.Count => 1;

	bool ICollection<T>.IsReadOnly => true;

	T IList<T>.this[int index]
	{
		get
		{
			if (index != 0)
			{
				throw new IndexOutOfRangeException();
			}
			return _item;
		}
		set
		{
			throw new NotSupportedException();
		}
	}

	public <>z__ReadOnlySingleElementList(T item)
	{
		_item = item;
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return new Enumerator(_item);
	}

	void ICollection.CopyTo(Array array, int index)
	{
		array.SetValue(_item, index);
	}

	int IList.Add(object? value)
	{
		throw new NotSupportedException();
	}

	void IList.Clear()
	{
		throw new NotSupportedException();
	}

	bool IList.Contains(object? value)
	{
		return EqualityComparer<T>.Default.Equals(_item, (T)value);
	}

	int IList.IndexOf(object? value)
	{
		return (!EqualityComparer<T>.Default.Equals(_item, (T)value)) ? (-1) : 0;
	}

	void IList.Insert(int index, object? value)
	{
		throw new NotSupportedException();
	}

	void IList.Remove(object? value)
	{
		throw new NotSupportedException();
	}

	void IList.RemoveAt(int index)
	{
		throw new NotSupportedException();
	}

	IEnumerator<T> IEnumerable<T>.GetEnumerator()
	{
		return new Enumerator(_item);
	}

	void ICollection<T>.Add(T item)
	{
		throw new NotSupportedException();
	}

	void ICollection<T>.Clear()
	{
		throw new NotSupportedException();
	}

	bool ICollection<T>.Contains(T item)
	{
		return EqualityComparer<T>.Default.Equals(_item, item);
	}

	void ICollection<T>.CopyTo(T[] array, int arrayIndex)
	{
		array[arrayIndex] = _item;
	}

	bool ICollection<T>.Remove(T item)
	{
		throw new NotSupportedException();
	}

	int IList<T>.IndexOf(T item)
	{
		return (!EqualityComparer<T>.Default.Equals(_item, item)) ? (-1) : 0;
	}

	void IList<T>.Insert(int index, T item)
	{
		throw new NotSupportedException();
	}

	void IList<T>.RemoveAt(int index)
	{
		throw new NotSupportedException();
	}
}
