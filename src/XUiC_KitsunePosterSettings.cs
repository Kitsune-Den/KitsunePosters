using System.Collections.Generic;

namespace KitsunePosters
{
    /// <summary>
    /// The clickable settings window: a per-machine image toggle for every
    /// player, and for admins the server's shared-pictures switch and its
    /// site allowlist with add/remove buttons (the server refuses edits from
    /// anyone else and the window says so). Opened from a poster's E menu or with `kposters menu`.
    /// </summary>
    public class XUiC_KitsunePosterSettings : XUiController
    {
        public const string GroupName = "kitsunePosterSettings";
        private const int RowCount = 8;

        private XUiC_TextInput input;
        private XUiV_Label status;
        private XUiV_Label hint;
        private XUiV_Label toggleLabel;
        private XUiV_Label toggleState;
        private XUiV_Label uploadsLabel;
        private XUiV_Label uploadsState;
        private readonly XUiV_Label[] rows = new XUiV_Label[RowCount];
        private readonly string[] shown = new string[RowCount];

        public override void Init()
        {
            base.Init();
            input = GetChildById("siteInput") as XUiC_TextInput;
            status = (XUiV_Label)GetChildById("status").ViewComponent;
            hint = (XUiV_Label)GetChildById("hint").ViewComponent;
            toggleLabel = (XUiV_Label)GetChildById("toggleLabel").ViewComponent;
            toggleState = (XUiV_Label)GetChildById("toggleState").ViewComponent;
            uploadsLabel = GetChildById("uploadsLabel")?.ViewComponent as XUiV_Label;
            uploadsState = GetChildById("uploadsState")?.ViewComponent as XUiV_Label;

            Wire("btnToggle", ToggleImages);
            Wire("btnUploads", () => PosterNet.Send(PosterNet.CurrentUploads
                ? NetPackageKitsunePosters.Op.UploadsOff
                : NetPackageKitsunePosters.Op.UploadsOn, ""));
            Wire("btnAdd", AddSite);
            Wire("btnAllowAll", () => PosterNet.Send(NetPackageKitsunePosters.Op.AllowAll, ""));
            Wire("btnCloseSettings", () => xui.playerUI.windowManager.Close(GroupName));
            for (int i = 0; i < RowCount; i++)
            {
                int row = i; // captured
                rows[i] = (XUiV_Label)GetChildById("row" + i).ViewComponent;
                Wire("btnRemove" + i, () => RemoveRow(row));
            }
            PosterNet.Changed += Refresh;
        }

        private void Wire(string _id, System.Action _onPress)
        {
            var child = GetChildById(_id);
            if (child == null)
            {
                Log.Warning($"[KitsunePosters] Settings window: no '{_id}' in the XML; its button does nothing.");
                return;
            }
            child.OnPress += (_s, _b) =>
            {
                Log.Out($"[KitsunePosters] Settings window: {_id} pressed.");
                _onPress();
            };
        }

        public override void OnOpen()
        {
            base.OnOpen();
            hint.Text = "";
            PosterNet.Ask();
            Refresh();
        }

        private void ToggleImages()
        {
            PosterSettings.SetShowRemoteImages(!PosterSettings.ShowRemoteImages);
            PosterRegistry.Reapply();
            Refresh();
        }

        private void AddSite()
        {
            string site = input?.Text?.Trim();
            if (string.IsNullOrEmpty(site))
            {
                return;
            }
            PosterNet.Send(NetPackageKitsunePosters.Op.Add, site);
            if (input != null)
            {
                input.Text = "";
            }
        }

        private void RemoveRow(int _row)
        {
            if (shown[_row] != null)
            {
                PosterNet.Send(NetPackageKitsunePosters.Op.Remove, shown[_row]);
            }
        }

        private static string OnOff(bool _on) => _on
            ? "[00E676]" + PosterText.Get("kpostersOn") + "[-]"
            : "[FF5252]" + PosterText.Get("kpostersOff") + "[-]";

        private void Refresh()
        {
            toggleLabel.Text = PosterText.Get("kpostersShowImages");
            toggleState.Text = OnOff(PosterSettings.ShowRemoteImages);
            if (uploadsLabel != null && uploadsState != null)
            {
                uploadsLabel.Text = PosterText.Get("kpostersPlayerPictures");
                uploadsState.Text = PosterNet.Remote && PosterNet.ServerDomains == null
                    ? "..."
                    : OnOff(PosterNet.CurrentUploads);
            }

            string csv = PosterNet.CurrentCsv;
            var domains = new List<string>();
            bool allowAll = false;
            if (csv != null)
            {
                foreach (var d in csv.Split(','))
                {
                    var trimmed = d.Trim();
                    if (trimmed == "*")
                    {
                        allowAll = true;
                    }
                    else if (trimmed.Length > 0)
                    {
                        domains.Add(trimmed);
                    }
                }
            }

            if (csv == null)
            {
                status.Text = PosterText.Get("kpostersAsking");
            }
            else if (allowAll)
            {
                status.Text = PosterText.Get("kpostersEverySite");
            }
            else if (domains.Count == 0)
            {
                status.Text = PosterText.Get("kpostersNoSites");
            }
            else
            {
                status.Text = PosterText.Get("kpostersTheseSites");
            }

            for (int i = 0; i < RowCount; i++)
            {
                shown[i] = i < domains.Count ? domains[i] : null;
                rows[i].Text = shown[i] ?? "";
            }

            if (PosterNet.LastDenied)
            {
                hint.Text = PosterText.Get("kpostersAdminsOnly");
                PosterNet.LastDenied = false;
            }
            else if (domains.Count > RowCount)
            {
                hint.Text = PosterText.Get("kpostersMoreSites", domains.Count - RowCount);
            }
            else
            {
                hint.Text = PosterText.Get("kpostersSubdomains");
            }
        }

        public static void Open()
        {
            var ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            if (ui == null)
            {
                return;
            }
            if (ui.windowManager.GetWindow(GroupName) == null)
            {
                // Happens when a server pushes XUi configs from an older copy
                // of the mod: the client code is current but the window's XML
                // never arrived.
                Log.Warning("[KitsunePosters] Settings window XML not loaded (older mod copy on the server?). Falling back to the console: kposters / kpadmin domains.");
                GameManager.ShowTooltip(ui.entityPlayer, PosterText.Get("kpostersNoWindow"), string.Empty, "ui_denied");
                return;
            }
            if (!ui.windowManager.IsWindowOpen(GroupName))
            {
                ui.windowManager.Open(GroupName, _bModal: true);
            }
        }
    }
}
