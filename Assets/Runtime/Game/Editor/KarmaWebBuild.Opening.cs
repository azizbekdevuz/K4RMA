using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace KarmaPrototype
{
    public static partial class KarmaWebBuild
    {
        // The title and training room only need player, tutorial and interface art.
        // Full-resolution arenas and guardian sheets stay in the encounter bundles.
        static void CreateOpeningArtwork()
        {
            AssetDatabase.CreateFolder(ResourceRoot, OpeningFolder);
            var full = AssetDatabase.LoadAssetAtPath<KarmaArtworkSettings>("Assets/Data/Resources/KarmaArtworkSettings.asset");
            var opening = UnityEngine.Object.Instantiate(full);
            var sprites = UnityEngine.ScriptableObject.CreateInstance<KarmaSpriteLibrary>();
            var openingSheets = full.spriteLibrary.sheets.Where(sheet => sheet.id is "UI" or "PlayerVFX" or "HitVFX").ToArray();
            var masks = openingSheets.Select(sheet => BuildMask(sheet, full)).ToArray();
            CreateOpeningScreens(masks);
            sprites.sheets = masks.Select(mask => new KarmaSpriteLibrary.Sheet {
                id = mask.id, source = mask.destination,
                sprites = AssetDatabase.LoadAllAssetsAtPath(mask.destination).OfType<UnityEngine.Sprite>()
                    .Where(sprite => mask.regions.Any(region => region.name == sprite.name)).ToArray()
            }).ToArray();
            foreach (var mask in masks)
                foreach (var region in mask.regions)
                    if (sprites.Get(mask.id, region.name) == null)
                        throw new BuildFailedException($"Missing opening sprite {mask.id}/{region.name}.");
            opening.spriteLibrary = sprites;
            opening.skillIcons = full.skillIcons.Select(icon => sprites.Get("UI", icon.name)).ToArray();
            opening.hitEffect = sprites.Get("HitVFX", full.hitEffect.name);
            opening.dojoBackground = opening.mountainBackground = null;
            opening.dojoPanorama = opening.mountainPanorama = null;
            opening.menuBackground = null;
            opening.neutralGuardian = null;
            opening.playerHurt = opening.playerDeath = null;
            AssetDatabase.CreateAsset(sprites, OpeningAssets + "/Sprites.asset");
            AssetDatabase.CreateAsset(opening, OpeningAssets + "/Artwork.asset");
        }


        [Serializable]
        sealed class AtlasMask
        {
            public string id, source, destination;
            public Region[] regions;
        }

        [Serializable]
        sealed class Region
        {
            public string name;
            public int x, y, width, height;
        }

        static AtlasMask BuildMask(KarmaSpriteLibrary.Sheet sheet, KarmaArtworkSettings settings)
        {
            // Keep the original sprite coordinates, pixels, sampling border, pivots and import settings.
            bool VisibleInTraining(UnityEngine.Sprite sprite) => sheet.id switch
            {
                "UI" => sprite.name is "FilledSlot" or "LongRule" or "Health" or "HealthOutline"
                    || settings.skillIcons.Contains(sprite),
                "HitVFX" => sprite.name is "Burst" or "Cross" || sprite == settings.hitEffect,
                "PlayerVFX" => sprite.name is "Slash" or "FollowThrough" or "Rising" or "AirSlash"
                    or "Wave" or "Guard" or "Barrier" or "PierceTrail" or "Recovery",
                _ => false
            };
            if (sheet.poses != null && sheet.poses.Length != 0)
                throw new BuildFailedException($"Opening sheet {sheet.id} needs logical pose aliases.");
            string destination = OpeningAssets + "/" + sheet.id + ".png";
            if (!AssetDatabase.CopyAsset(sheet.source, destination))
                throw new BuildFailedException($"Could not stage opening sheet {sheet.source}.");
            return new AtlasMask { id = sheet.id, source = sheet.source, destination = destination,
                regions = sheet.sprites.Where(VisibleInTraining).Select(sprite => new Region {
                    name = sprite.name, x = (int)sprite.rect.x, y = (int)sprite.rect.y,
                    width = (int)sprite.rect.width, height = (int)sprite.rect.height
                }).ToArray()
            };
        }

        [Serializable]
        sealed class OpeningMedia
        {
            public string screens, music, title, arena, fontSource, fontOutput;
            public AtlasMask[] atlases;
            public string[] images;
        }

        static void CreateOpeningScreens(AtlasMask[] atlases)
        {
            AssetDatabase.CreateFolder(OpeningAssets, "Screens");
            var audio = AssetDatabase.LoadAssetAtPath<KarmaSfxLibrary>("Assets/Audio/Resources/KarmaSfxLibrary.asset");
            var settings = new OpeningMedia
            {
                screens = OpeningAssets + "/Screens",
                atlases = atlases,
                fontSource = "Assets/Arts/Resources/UI/KarmaHangul.ttf",
                fontOutput = OpeningAssets + "/KarmaOpeningFont.ttf",
                music = "Library/KarmaWebBuild/music",
                title = AssetDatabase.GetAssetPath(audio.Clips[(int)KarmaSfxId.MenuMainTheme + audio.DefaultMenuTrack]),
                arena = AssetDatabase.GetAssetPath(audio.Clips[(int)KarmaSfxId.AmbArenaLoop]),
                images = KarmaOpeningTextures.ResourcePaths.Select(key => "Assets/Arts/Resources/" + key + ".png").ToArray()
            };
            var start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WindowsEditor ? "python" : "python3",
                Arguments = "tools/web/prepare-opening.py",
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true
            };
            using (var encoder = System.Diagnostics.Process.Start(start))
            {
                encoder.StandardInput.WriteLine(UnityEngine.JsonUtility.ToJson(settings));
                encoder.StandardInput.Close();
                string error = encoder.StandardError.ReadToEnd();
                encoder.WaitForExit();
                if (encoder.ExitCode != 0) throw new BuildFailedException("Could not prepare opening media: " + error);
            }
            AssetDatabase.ImportAsset(settings.fontOutput, ImportAssetOptions.ForceSynchronousImport);
            foreach (var atlas in atlases) AssetDatabase.ImportAsset(atlas.destination, ImportAssetOptions.ForceUpdate);
            foreach (string source in settings.images)
                AssetDatabase.ImportAsset(settings.screens + "/" + Path.GetFileNameWithoutExtension(source) + ".bytes",
                    ImportAssetOptions.ForceSynchronousImport);
        }

        static void CreateOpeningAudio()
        {
            var full = AssetDatabase.LoadAssetAtPath<KarmaSfxLibrary>("Assets/Audio/Resources/KarmaSfxLibrary.asset");
            var opening = UnityEngine.Object.Instantiate(full);
            var first = (int)KarmaSfxId.MenuMainTheme;
            for (int index = first; index <= (int)KarmaSfxId.MenuFourGuardiansB; index++)
                if (index != first + full.DefaultMenuTrack) opening.Clips[index] = null;
            for (int index = 0; index < opening.Clips.Length; index++)
            {
                var cue = (KarmaSfxId)index;
                bool guardianAttack = cue >= KarmaSfxId.RsDashStart && cue <= KarmaSfxId.GdUltimate
                    || cue >= KarmaSfxId.SwPerSwordThunder && cue <= KarmaSfxId.GdDomeFailure;
                if (guardianAttack && cue is not (KarmaSfxId.SwWaveLaunch or KarmaSfxId.SwWaveImpact
                    or KarmaSfxId.GdShieldActivate or KarmaSfxId.GdBasicSwing))
                    opening.Clips[index] = null;
            }
            opening.Clips[(int)KarmaSfxId.CombatBossSpinningStars] = null;
            opening.Clips[first + full.DefaultMenuTrack] = null;
            opening.Clips[(int)KarmaSfxId.AmbArenaLoop] = null;
            AssetDatabase.CreateAsset(opening, OpeningAssets + "/Audio.asset");
        }
    }
}
