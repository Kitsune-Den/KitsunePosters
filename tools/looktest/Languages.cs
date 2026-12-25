// POSTERS_LOOK_MODE=languages: every text of the mod in all 13 game languages, in one run. For each language it
//   checks each localization key, the E menu entry, and every reason a picture can't be shared,
//   opens the settings window next to a board whose site was blocked, measures how far each label had to shrink,
//   and opens the item window on the block with the longest description and measures that it fits.
// One picture of each per language. The mod is reached by reflection, so an older build (POSTERS_BUILD=old) runs too.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace PostersLook
{
    public partial class Look
    {
        private static readonly string[] Languages = { "english", "german", "spanish", "french", "italian", "japanese",
            "koreana", "polish", "brazilian", "russian", "turkish", "schinese", "tchinese" };

        private static Type ModType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "KitsunePosters")
                .Select(a => a.GetType("KitsunePosters." + name)).FirstOrDefault(t => t != null);
        }

        private static object Call(string type, string method, params object[] args)
        {
            var m = ModType(type)?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
            return m?.Invoke(null, args);
        }

        private IEnumerator Picture(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Dir, name + ".jpg"), t.EncodeToJPG(90));
            Destroy(t);
        }

        private static void Labels(XUiController c, List<XUiV_Label> into)
        {
            if (c.ViewComponent is XUiV_Label l && l.label != null && l.label.isActiveAndEnabled && !string.IsNullOrEmpty(l.Text)) into.Add(l);
            foreach (var child in c.Children) Labels(child, into);
        }

        /// How small this label's letters get with another text; the label keeps the text it has.
        private void Fits(XUiV_Label l, string key, string text)
        {
            string was = l.label.text;
            l.label.text = text;
            l.label.ProcessText();
            float ratio = (float)l.label.finalFontSize / l.FontSize;
            string line = $"{key} in {l.ID}: {l.label.finalFontSize} of {l.FontSize}, {l.label.printedSize.y:F0} of {l.label.height} high";
            if (ratio < 0.7f || l.label.printedSize.y > l.label.height + 1) Check(false, line);
            else Say("    " + line);
            l.label.text = was;
            l.label.ProcessText();
        }

        /// The keys of the mod's own CSV that are in it for this language.
        private static List<string> OwnKeys()
        {
            string path = Path.Combine(ModManager.GetMod("KitsunePosters").Path, "Config/Localization.csv");
            return File.ReadAllLines(path).Skip(1).Select(l => l.Split(',')[0]).Where(k => k != "").ToList();
        }

        private IEnumerator RunLanguages()
        {
            Vector3 at = me.position + LevelDir(me.position, 34f) * 20f;
            fx = Utils.Fastfloor(at.x); fz = Utils.Fastfloor(at.z); fy = world.GetHeight(fx, fz);
            BlockValue concrete = Block.GetBlockValue("concreteShapes:cube");
            for (int x = -5; x <= 5; x++)
                for (int z = -6; z <= 3; z++)
                {
                    world.SetBlockRPC(new Vector3i(fx + x, fy, fz + z), concrete);
                    for (int y = 1; y <= 6; y++) world.SetBlockRPC(new Vector3i(fx + x, fy + y, fz + z), z == 1 && y < 6 ? concrete : BlockValue.Air);
                }
            yield return new WaitForSecondsRealtime(2f);
            Block board = Block.GetBlockByName("kitsunePoster3x2");
            Vector3i pos = new Vector3i(fx + 1, fy + 1, fz);
            Place(board.GetBlockName(), FindRotation(board, Vector3.forward, Vector3.up), pos);
            yield return new WaitForSecondsRealtime(1f);
            Check(Text(pos, "[blocked: pictures.example]"), "the board takes a text");
            me.SetPosition(new Vector3(fx + 0.5f, fy + 1.05f, fz - 2.2f));
            me.SetRotation(Vector3.zero);
            yield return new WaitForSecondsRealtime(1.5f);

            var ui = me.PlayerUI;
            var xui = ui.xui;
            var wm = ui.windowManager;
            wm.SetHUDEnabled(GUIWindowManager.HudEnabledStates.Enabled);
            const string group = "kitsunePosterSettings";
            var keys = OwnKeys();
            var english = keys.ToDictionary(k => k, k => Localization.Get(k));
            string longest = keys.Where(k => k.EndsWith("Desc")).OrderByDescending(k => english[k].Length).First();
            var item = new ItemStack(Block.GetBlockValue(longest.Replace("Desc", "")).ToItemValue(), 1);
            Say($"{keys.Count} keys; item window shows {longest}");
            var reasons = ModType("PosterText")?.GetField("ReasonKeys")?.GetValue(null) as Dictionary<string, string>;
            bool old = reasons == null;
            if (old) Say("this build has no translated reasons");

            if (!old)
            {
                // A Japanese keyboard types wide spaces and digits.
                const string link = "https://i.imgur.com/a.png";
                foreach (string s in new[] { link + " 90 fit", link + "\u3000\uFF19\uFF10\u3000\uFF46\uFF49\uFF54" })
                    Check((string)Call("PosterUrl", "Extract", s) == link && (int)Call("PosterUrl", "ExtractTurn", s) == 1
                        && Call("PosterUrl", "ExtractMode", s).ToString() == "Fit", "link, turn and fit read from: " + s);
            }

            foreach (string lang in old ? new[] { "english" } : Languages)
            {
                // The game drops the languages it doesn't use, so each one is read from the files again.
                Localization.LoadAndSelectLanguage(true);
                Localization.LoadPatchDictionaries("KitsunePosters", Path.Combine(ModManager.GetMod("KitsunePosters").Path, "Config"), true);
                Localization.currentLanguageIndex = Localization.languageToColumnIndex[lang];
                Say($"-- {lang}, active: {Localization.ActiveLanguage}");
                foreach (string k in keys)
                {
                    string t = Localization.Get(k);
                    // The 1x1 names of sizes and one-word labels can match English; whole sentences can't.
                    if (t == k || (lang != "english" && t == english[k] && english[k].Contains(" ") && english[k].Length > 24)) Check(false, $"{k} is not translated: {t}");
                }

                Text(pos, $"[blocked: {lang}.pictures.example]"); // the game never changes language with a board already drawn
                BlockValue bv = world.GetBlock(pos);
                xui.RadialWindow.SetCurrentBlockData(world, pos, bv, me);
                var entries = xui.RadialWindow.menuItem.Where((m, i) => xui.RadialWindow.menuItemState[i]).Select(m => m.SelectionText).ToList();
                Check(entries.Count > 1 && !entries.Any(e => e.Contains("blockcommand") || e.Contains("kposters")), "E menu: " + string.Join(" | ", entries));
                xui.RadialWindow.ResetRadialEntries();

                if (!old)
                {
                    int bad = 0;
                    foreach (var pair in reasons)
                    {
                        string sent = pair.Key.Replace("{0}", "7").Replace("{1}", "256");
                        string shown = (string)Call("PosterText", "Reason", sent);
                        bool ok = !shown.Contains("{") && (lang == "english" ? shown == sent : shown != sent)
                            && (!pair.Key.Contains("{0}") || shown.Contains("7")) && (!pair.Key.Contains("{1}") || shown.Contains("256"));
                        if (!ok) { bad++; Say($"  reason not translated: {sent} -> {shown}"); }
                    }
                    Check(bad == 0, $"{reasons.Count} reasons a picture can't be shared");
                    Check((string)Call("PosterText", "Reason", "something new") == "something new", "an unknown reason is shown as it came");
                }

                wm.CloseAllOpenModalWindows();
                XUi.ReloadWindow(ui, group);
                Call("PosterRegistry", "Reapply");
                yield return new WaitForSecondsRealtime(0.4f);
                Call("XUiC_KitsunePosterSettings", "Open");
                yield return new WaitForSecondsRealtime(0.8f);
                Check(wm.IsWindowOpen(group), "the settings window is open");
                var labels = new List<XUiV_Label>();
                Labels(xui.FindWindowGroupByName(group), labels);
                foreach (var l in labels)
                {
                    float ratio = (float)l.label.finalFontSize / l.FontSize;
                    if (ratio < 0.99f) Say($"    shrunk to {ratio:P0} of {l.FontSize}: {l.Text}");
                    if (ratio < 0.7f) Check(false, "too small to read well: " + l.Text);
                }
                foreach (var swap in new Dictionary<string, string[]> {
                    { "status", new[] { "kpostersAsking", "kpostersEverySite", "kpostersNoSites", "kpostersTheseSites" } },
                    { "hint", new[] { "kpostersAdminsOnly", "kpostersMoreSites", "kpostersSubdomains" } } })
                {
                    var l = xui.FindWindowGroupByName(group).GetChildById(swap.Key).ViewComponent as XUiV_Label;
                    if (old) break;
                    foreach (string k in swap.Value) Fits(l, k, string.Format(Localization.Get(k), 12));
                }
                Check(labels.Count >= 10, $"{labels.Count} labels on the window");
                var mesh = (world.GetTileEntity(pos) as TileEntityComposite)?.GetFeature<TEFeatureSignable>()?.smartTextMesh?.FirstOrDefault(m => m != null);
                string note = mesh?.UnwrappedText ?? "";
                bool drawn = note != "" && mesh.CanRenderString(note);
                Check(note.Contains(lang + ".pictures.example") && (old || lang == "english" || !note.Contains("[blocked:")), $"board says {note}, every letter in the board's font: {drawn}");
                yield return Picture("window-" + lang);
                wm.Close(group);

                wm.Open("backpack", false);
                yield return new WaitForSecondsRealtime(0.4f);
                var info = xui.FindWindowGroupByName("backpack").GetChildByType<XUiC_ItemInfoWindow>();
                var stack = xui.FindWindowGroupByName("backpack").GetChildrenByType<XUiC_ItemStack>().First();
                info.ViewComponent.IsVisible = true;
                info.SetInfo(item, stack, XUiC_ItemActionList.ItemActionListTypes.Item);
                info.showStats = false;
                info.IsDirty = true;
                info.RefreshBindings();
                yield return new WaitForSecondsRealtime(0.5f);
                var texts = new List<XUiV_Label>();
                Labels(info, texts);
                var d = texts.FirstOrDefault(l => l.Text == Localization.Get(longest));
                if (d == null) Check(false, "the item window doesn't show the description");
                else Check(d.label.printedSize.y <= 266f && d.label.finalFontSize >= d.FontSize * 0.7f,
                    $"description takes {d.label.printedSize.y:F0} of 266 high, letters {d.label.finalFontSize} of {d.FontSize}");
                if (d != null)
                    foreach (string k in keys.Where(k => k.EndsWith("Desc"))) Fits(d, k, Localization.Get(k));
                yield return Picture("item-" + lang);
                wm.Close("backpack");
            }
        }
    }
}
