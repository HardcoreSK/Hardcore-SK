// Mad Skills 2.8.0 by Ratysz. GPL-3.0. HSK adaptation, 2026-12-27.
using RimWorld;
using Verse;
using UnityEngine;
using System.Collections.Generic;

namespace RTMadSkills
{
	// Preserve the HSK trait definition, including any degree data and offsets
	// added by other mods. Apply the alternative after loading translations.
	[StaticConstructorOnStartup]
	internal static class ModSettingsDefJockey
	{
		private static readonly StatModifier bonus = new StatModifier
		{
			stat = StatDefOf.GlobalLearningFactor, value = 0.25f
		};
		private static readonly TraitDegreeData data = TraitDefOf.GreatMemory.degreeDatas[0];
		private static readonly string original = data.description;

		static ModSettingsDefJockey() => ApplyChanges(ModSettings.greatMemoryAltered);

		public static void ApplyChanges(bool altered)
		{
			if (altered)
			{
				data.statOffsets ??= new List<StatModifier>();
				if (!data.statOffsets.Contains(bonus)) data.statOffsets.Add(bonus);
				data.description = "MadSkills_AlternativeGreatMemoryDescription".Translate();
			}
			else
			{
				data.statOffsets?.Remove(bonus);
				data.description = original;
			}
		}
	}

	public class ModSettings : Verse.ModSettings
	{
		public static bool tiered = false;
		public static bool useSkillThresholds = true;
		private string decayBuffer, limitBuffer, saturationBuffer;
		public static bool greatMemoryAltered = true;
		private static int multiplierPercentage = 0;
		public static float multiplier
		{
			get
			{
				return multiplierPercentage / 100.0f;
			}
			set
			{
				multiplierPercentage = Mathf.Clamp(Mathf.RoundToInt(value * 100), 0, 10000);
			}
		}
		public static float dailyXPSaturationThreshold = 4000.0f;
		public static float saturatedXPMultiplier
		{
			get
			{
				return saturatedXPmultiplierPercentage / 100.0f;
			}
			set
			{
				saturatedXPmultiplierPercentage = Mathf.Clamp(Mathf.RoundToInt(value * 100), 0, 10000);
			}
		}
		private static int saturatedXPmultiplierPercentage = 20;

		public override void ExposeData()
		{
			float multiplier_shadow = multiplier;
			float saturatedXPMultiplier_shadow = saturatedXPMultiplier;
			Scribe_Values.Look(ref tiered, "tiered");
			Scribe_Values.Look(ref greatMemoryAltered, "greatMemoryAltered", true);
			Scribe_Values.Look(ref useSkillThresholds, "useSkillThresholds", true);
			Scribe_Values.Look(ref multiplier_shadow, "multiplier", 0f);
			Scribe_Values.Look(ref dailyXPSaturationThreshold, "dailyXPSaturationThreshold", 4000f);
			Scribe_Values.Look(ref saturatedXPMultiplier_shadow, "saturatedXPMultiplier", 0.2f);
			multiplier = multiplier_shadow;
			saturatedXPMultiplier = saturatedXPMultiplier_shadow;
			dailyXPSaturationThreshold = Mathf.Clamp(Mathf.RoundToInt(dailyXPSaturationThreshold), 0, 100000);
			base.ExposeData();
		}

		public string SettingsCategory()
		{
			return "MadSkills_SettingsCategory".Translate();
		}

		public void DoSettingsWindowContents(Rect rect)
		{
			Listing_Standard list = new Listing_Standard(GameFont.Small);
			list.ColumnWidth = Mathf.Min(rect.width, 720f);
			list.Begin(rect);
			list.Gap();
			{
				decayBuffer ??= multiplierPercentage.ToString();
				Rect rectLine = list.GetRect(Text.LineHeight);
				Rect rectLeft = rectLine.LeftHalf().Rounded();
				Rect rectRight = rectLine.RightHalf().Rounded();
				Rect rectPercent = rectRight.RightPartPixels(Text.LineHeight);
				rectRight = rectRight.LeftPartPixels(rectRight.width - Text.LineHeight);
				Widgets.DrawHighlightIfMouseover(rectLine);
				TooltipHandler.TipRegion(rectLine, "MadSkills_MultiplierTip".Translate());
				TextAnchor anchorBuffer = Text.Anchor;
				Text.Anchor = TextAnchor.MiddleLeft;
				Widgets.Label(rectLeft, "MadSkills_MultiplierLabel".Translate());
				Text.Anchor = anchorBuffer;
				Widgets.TextFieldNumeric(rectRight, ref multiplierPercentage, ref decayBuffer, 0, 10000);
				Widgets.Label(rectPercent, "%");
			}
			list.CheckboxLabeled(
				"MadSkills_TieredLabel".Translate(),
				ref tiered,
				"MadSkills_TieredTip".Translate());
			bool previousMemory = greatMemoryAltered;
			list.CheckboxLabeled(
				"MadSkills_AlterGreatMemoryLabel".Translate(),
				ref greatMemoryAltered,
				"MadSkills_AlterGreatMemoryTip".Translate());
			if (previousMemory != greatMemoryAltered) ModSettingsDefJockey.ApplyChanges(greatMemoryAltered);
			list.Gap();
			list.CheckboxLabeled("MadSkills_UseSkillThresholds".Translate(), ref useSkillThresholds,
				"MadSkills_UseSkillThresholdsTip".Translate());
			if (!useSkillThresholds)
			{
				int threshold = Mathf.RoundToInt(dailyXPSaturationThreshold);
				limitBuffer ??= threshold.ToString();
				Rect rectLine = list.GetRect(Text.LineHeight);
				Rect rectLeft = rectLine.LeftHalf().Rounded();
				Rect rectRight = rectLine.RightHalf().Rounded();
				Widgets.DrawHighlightIfMouseover(rectLine);
				TooltipHandler.TipRegion(rectLine, "MadSkills_DailyXPSaturationThresholdTip".Translate());
				TextAnchor anchorBuffer = Text.Anchor;
				Text.Anchor = TextAnchor.MiddleLeft;
				Widgets.Label(rectLeft, "MadSkills_DailyXPSaturationThresholdLabel".Translate());
				Text.Anchor = anchorBuffer;
				Widgets.TextFieldNumeric(rectRight, ref threshold, ref limitBuffer, 0, 100000);
				dailyXPSaturationThreshold = threshold;
			}
			{
				saturationBuffer ??= saturatedXPmultiplierPercentage.ToString();
				Rect rectLine = list.GetRect(Text.LineHeight);
				Rect rectLeft = rectLine.LeftHalf().Rounded();
				Rect rectRight = rectLine.RightHalf().Rounded();
				Rect rectPercent = rectRight.RightPartPixels(Text.LineHeight);
				rectRight = rectRight.LeftPartPixels(rectRight.width - Text.LineHeight);
				Widgets.DrawHighlightIfMouseover(rectLine);
				TooltipHandler.TipRegion(rectLine, "MadSkills_SaturatedXPMultiplierTip".Translate());
				TextAnchor anchorBuffer = Text.Anchor;
				Text.Anchor = TextAnchor.MiddleLeft;
				Widgets.Label(rectLeft, "MadSkills_SaturatedXPMultiplierLabel".Translate());
				Text.Anchor = anchorBuffer;
				Widgets.TextFieldNumeric(rectRight, ref saturatedXPmultiplierPercentage, ref saturationBuffer, 0, 10000);
				Widgets.Label(rectPercent, "%");
			}
			list.End();
		}
	}
}
