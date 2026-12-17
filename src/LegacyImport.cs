using System;
using System.IO;
using System.Windows.Forms;

namespace RobloxMultiHub
{
    static class LegacyImport
    {
        public static bool Offer()
        {
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string target = Path.Combine(roaming, "ValMultiRBX");
            if (Directory.Exists(target)) return true;

            string legacy = Path.Combine(roaming, "RobloxMultiHub");
            string accounts = Path.Combine(legacy, "accounts.dat");
            string settings = Path.Combine(legacy, "settings.json");
            if (!File.Exists(accounts) && !File.Exists(settings)) return true;

            DialogResult choice = GlassPrompt.Show(
                "Copy your existing MultiHub accounts, groups, presets, and window layout? Your original data will stay in its current folder.",
                "ValMultiRBX first launch", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (choice != DialogResult.Yes) return choice == DialogResult.No;

            try
            {
                Copy(legacy, target);
                return true;
            }
            catch (Exception ex)
            {
                GlassPrompt.Show("The import could not finish. Restart ValMultiRBX to try again.\r\n\r\n" + ex.Message,
                    "ValMultiRBX import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        internal static void Copy(string legacy, string target)
        {
            string accounts = Path.Combine(legacy, "accounts.dat");
            string settings = Path.Combine(legacy, "settings.json");
            string staging = target + ".import-" + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(staging);
                if (File.Exists(accounts)) File.Copy(accounts, Path.Combine(staging, "accounts.dat"));
                if (File.Exists(settings))
                {
                    AppSettings previous = Json.From<AppSettings>(File.ReadAllText(settings));
                    if (previous != null)
                    {
                        AppSettings imported = new AppSettings();
                        imported.Groups = previous.Groups;
                        imported.Layout = previous.Layout;
                        imported.Pinned = previous.Pinned;
                        imported.Presets = previous.Presets;
                        File.WriteAllText(Path.Combine(staging, "settings.json"), Json.To(imported));
                    }
                }
                Directory.Move(staging, target);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(staging))
                    {
                        File.Delete(Path.Combine(staging, "accounts.dat"));
                        File.Delete(Path.Combine(staging, "settings.json"));
                        Directory.Delete(staging);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
