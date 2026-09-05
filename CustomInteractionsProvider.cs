using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace Transmog
{
	// SPT 4.1 dropped IcyClawz.CustomInteractions, so the menu is rebuilt on the native
	// context menu mechanism. Dynamic items are registered through
	// ContextInteractions<EItemInfoButton>.method_2 (ContextInteractions.cs), and the
	// "Transmog" parent entry with a native submenu is attached to
	// EItemInfoButton.WatchProfile, a dogtag-only button which is never rendered for
	// non-dogtag items (ItemContextInteractionsSwitcher.IsActive returns false for them)
	// and whose click handler (ShowPlayerProfile) is a no-op without a dogtag.
	// Note: Harmony patches for this must target the non-generic derived classes
	// (BaseInventoryItemContextInteractions); detours on the closed generic
	// ContextInteractions<EItemInfoButton> silently fail.
	public static class CustomInteractionsProvider
	{
		public enum SlotType
		{
			Armor,
			Vest,
			Backpack,
			Eyewear,
			FaceCover,
			Headwear,
			Earpiece,
			ArmBand,
			Count
		}

		internal static StaticIcons StaticIcons
		{
			get
			{
				return EFTHardSettings.Instance.StaticIcons;
			}
		}

		private static readonly string[][] BASE_TEMPLATE_ID = {
			new[] { "5448e54d4bdc2dcc718b4568" },
			new[] { "5448e5284bdc2dcb718b4567" },
			new[] { "5448e53e4bdc2d60728b4567" },
			new[] { "5448e5724bdc2ddf718b4568" },
			new[] { "5a341c4686f77469e155819e" },
			new[] { "5a341c4086f77401f2541505" },
			new[] { "5645bcb74bdc2ded0b8b4578" },
			new[] { "5b3f15d486f77432d0509248", "6815465859b8c6ff13f94026" /*WTT - Pack 'n' Strap compatibility*/ }
		};

		private static readonly Dictionary<string, bool> matchCache = new Dictionary<string, bool>();

		public static MethodInfo DynamicInteractionMethod { get; private set; }

		public static bool ResolveDynamicInteractionMethod()
		{
			var method = AccessTools.Method(typeof(ContextInteractions<EItemInfoButton>), "method_2",
				new[] { typeof(string), typeof(string), typeof(Action), typeof(Sprite) });
			if (method == null)
			{
				Plugin.LogError("Unable to find ContextInteractions method_2 (dynamic interaction registration).");
				return false;
			}
			DynamicInteractionMethod = method;
			return true;
		}

		public static void AddDynamicInteraction(ContextInteractions<EItemInfoButton> contextInteractions, string id, string caption, Action callback)
		{
			DynamicInteractionMethod.Invoke(contextInteractions, new object[] { id, caption, callback, null });
		}

		public static Sprite GetTransmogIcon()
		{
			try
			{
				return StaticIcons.GetAttributeIcon(EItemAttributeId.ArmorType);
			}
			catch (Exception ex)
			{
				Plugin.LogError($"GetAttributeIcon({nameof(EItemAttributeId.ArmorType)}) failed: {ex.Message}");
				return null;
			}
		}

		public static bool HasAnyTransmogSlot(Item item)
		{
			var templateId = item.TemplateId;
			if (!matchCache.TryGetValue(templateId, out var cached))
			{
				cached = BASE_TEMPLATE_ID.Any(s => s.Any(s2 => CheckTemplateParent(item.Template, s2)));
				matchCache[templateId] = cached;
			}
			return cached;
		}

		public static bool[] GetAvailableSlots(Item item)
		{
			return BASE_TEMPLATE_ID.Select(s => s.Any(s2 => CheckTemplateParent(item.Template, s2))).ToArray();
		}

		public static void CreateTransmogMenu(ContextInteractions<EItemInfoButton> contextInteractions, Item item, bool[] available)
		{
			for (var i = 0; i < available.Length; i++)
			{
				if (!available[i])
				{
					continue;
				}
				var i1 = i;
				var showScav = Plugin.ShowScavInMenu.Value;
				var name = ((SlotType)i).ToString();
				var pmcCallname = showScav ? "PMC " : "";

				AddDynamicInteraction(contextInteractions, $"transmog_set_{i}", $"Set as {pmcCallname}{name}", () =>
				{
					NotificationManager.DisplayMessageNotification(
						$"Set {item.LocalizedShortName()} as Your PMC's visual {name.ToLowerInvariant()}.");
					Plugin.PmcEquipments[i1].Set(item);
				});
				if (showScav)
				{
					AddDynamicInteraction(contextInteractions, $"transmog_setscav_{i}", $"Set as Scav {name}", () =>
					{
						NotificationManager.DisplayMessageNotification(
							$"Set {item.LocalizedShortName()} as Your Scav's visual {name.ToLowerInvariant()}.");
						Plugin.ScavEquipments[i1].Set(item);
					});
				}
				AddDynamicInteraction(contextInteractions, $"transmog_hide_{i}", $"Hide {pmcCallname}{name}", () =>
				{
					NotificationManager.DisplayMessageNotification(
						$"Your PMC's {name.ToLowerInvariant()} will be visually hidden.");
					Plugin.PmcEquipments[i1].Hide();
				});
				if (showScav)
				{
					AddDynamicInteraction(contextInteractions, $"transmog_hidescav_{i}", $"Hide Scav {name}", () =>
					{
						NotificationManager.DisplayMessageNotification(
							$"Your Scav's {name.ToLowerInvariant()} will be visually hidden.");
						Plugin.ScavEquipments[i1].Hide();
					});
				}
				if (Plugin.PmcEquipments[i1].HasEffect())
				{
					AddDynamicInteraction(contextInteractions, $"transmog_reset_{i}", $"Reset {pmcCallname}{name}", () =>
					{
						NotificationManager.DisplayMessageNotification(
							$"Your PMC's {name.ToLowerInvariant()} will be shown normally.");
						Plugin.PmcEquipments[i1].Reset();
					});
				}
				if (showScav && Plugin.ScavEquipments[i1].HasEffect())
				{
					AddDynamicInteraction(contextInteractions, $"transmog_resetscav_{i}", $"Reset Scav {name}", () =>
					{
						NotificationManager.DisplayMessageNotification(
							$"Your Scav's {name.ToLowerInvariant()} will be shown normally.");
						Plugin.ScavEquipments[i1].Reset();
					});
				}
			}
		}

		public static bool CheckTemplateParent(ItemTemplate template, string id)
		{
			if (template._id == id)
				return true;
			if (template.Parent != null)
				return CheckTemplateParent(template.Parent, id);
			return false;
		}
	}
}
