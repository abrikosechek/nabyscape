using System;
using System.IO;
using System.Text.Json;

namespace NabyScape;

internal static class InstallationInputTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Check(bool value){if(!value)throw new Exception("Assertion failed");}
        static void Reject(Action action){try{action();}catch(IOException){return;}catch(InvalidDataException){return;}throw new Exception("Unsafe input accepted");}
        test("Fresh profiles use the complete bundled preferences and keep personal paths out",()=>
        {
            using var stream=typeof(FactoryDefaults).Assembly.GetManifestResourceStream("NabyScape.DefaultPreferences.json")!;
            using var json=JsonDocument.Parse(stream);
            foreach(var property in typeof(Settings).GetProperties(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance))
                if(property.CanWrite && property.Name!="Shortcuts")Check(json.RootElement.TryGetProperty(property.Name,out _));
            var defaults=FactoryDefaults.Create();Check(defaults.LyricsEnabled && defaults.ClipboardHistory && defaults.DownloadsEnabled && defaults.AutoStart && defaults.NotificationDelivery=="Both" && !defaults.AutoDownloadUpdates);
            Check(defaults.Monitor=="" && defaults.DisplayMode=="Primary" && defaults.WeatherCity=="" && defaults.WeatherLatitude==null && defaults.DownloadsFolder=="" && defaults.CountdownSoundFile=="" && defaults.Shortcuts.Count==2);
            string root=Path.Combine(Path.GetTempPath(),"NabyScape-fresh-preference-fixture-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new Store(root);var fresh=store.Load<Settings>("settings");Check(JsonSerializer.Serialize(fresh)==JsonSerializer.Serialize(defaults));
                fresh.LyricsEnabled=false;fresh.NotificationDelivery="Off";store.Save("settings",fresh);
                var existing=store.Load<Settings>("settings");Check(!existing.LyricsEnabled && existing.NotificationDelivery=="Off");
            }
            finally{foreach(string file in Directory.GetFiles(root))File.Delete(file);Directory.Delete(root);}
            Check(Installer.Uninstaller.Contains("Get-NabyDataRoots") && Installer.Uninstaller.Contains("Remove-NabySavedKeys") && Installer.Uninstaller.Contains("Also remove my data and downloaded ASR / TTS models"));
        });
        test("Installer rollback copies the verified legacy binary in place without accepting corrupt bytes",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"NabyScape-restore-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try
            {
                string source=Path.Combine(root,"previous.exe"),target=Path.Combine(root,"NabyScape.exe");File.WriteAllText(source,"saved executable");File.WriteAllText(target,"current executable");
                Reject(()=>UpdateRecovery.RestoreLegacyBinary(source,target,new string('A',64)));
                Check(File.ReadAllText(target)=="current executable" && Directory.GetFiles(root).Length==2);
                string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));
                UpdateRecovery.RestoreLegacyBinary(source,target,hash);Check(File.ReadAllText(target)=="saved executable" && Directory.GetFiles(root).Length==2);
            }
            finally{foreach(string file in Directory.GetFiles(root))File.Delete(file);Directory.Delete(root);}
        });
        test("Panel navigation migrates every legacy style and imported layout to dots",()=>
        {
            foreach(string style in new[]{"Icons","IconsLabels","Text","Dots","invalid"})
            {
                var settings=new Settings{CategoryStyle=style,LaunchStyle="Icons"};settings.Normalize();Check(settings.CategoryStyle=="Dots" && settings.LaunchStyle=="Icons");
                var imported=new Settings();CustomizationProfile.Import(JsonSerializer.Serialize(new{format="luma.layout.v1",values=new{CategoryStyle=style}}),imported);Check(imported.CategoryStyle=="Dots");
            }
            Check(new Settings().CategoryStyle=="Dots" && FactoryDefaults.Create().CategoryStyle=="Dots");
        });
        test("Installer accepts dedicated custom folders and rejects root data relative and network paths",()=>
        {
            string custom=Path.Combine(Path.GetTempPath(),"NabyScape-install-fixture","NabyScape");
            Check(Path.GetFileName(InstallPaths.Default)=="NabyScape" && InstallPaths.Validate(custom)==custom);
            Check(InstallPaths.FromArguments(new[]{"--silent","--install-dir",custom},InstallPaths.Default)==custom);
            Check(InstallPaths.FromArguments(Array.Empty<string>(),InstallPaths.Legacy)==InstallPaths.Legacy);
            foreach(string path in new[]{@"C:\",@"C:\Users",@"NabyScape",@"\\server\Apps\NabyScape",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NabyScape")})Reject(()=>InstallPaths.Validate(path));
            Reject(()=>InstallPaths.FromArguments(new[]{"--install-dir"},custom));
            Reject(()=>InstallPaths.FromArguments(new[]{"--install-dir",custom,"--install-dir",custom},custom));
        });
    }
}
