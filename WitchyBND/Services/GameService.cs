using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using SoulsFormats;
using WitchyBND.Errors;
using WitchyBND.Parsers;
using WitchyLib;

namespace WitchyBND.Services;

public interface IGameService
{

    public enum GameDeterminationType
    {
        PARAM,
        PARAMBND,
        Other
    }
    ConcurrentDictionary<WBUtil.GameType, ConcurrentDictionary<string, PARAMDEF>> ParamdefStorage { get; }

    ConcurrentDictionary<WBUtil.GameType, ConcurrentDictionary<string, ConcurrentDictionary<int, string>>> NameStorage
    {
        get;
    }

    Dictionary<string, string> Ac6TentativeParamTypes { get; }
    ConcurrentDictionary<string, (WBUtil.GameType, ulong)> KnownGamePathsForParams { get; }

    (WBUtil.GameType, ulong) DetermineGameType(string path, GameDeterminationType type, WBUtil.GameType? game = null,
        ulong regVer = 0);

    void PopulateParamdex(WBUtil.GameType game);
    void PopulateTAETemplates();
    TAE.Template GetTAETemplate(WBUtil.GameType game);
    void UnpackParamdex();
    void PopulateNames(WBUtil.GameType game, string paramName);
}

public class GameService : IGameService
{
    private IErrorService _errorService;
    private IOutputService output;

    public GameService(IErrorService errorService, IOutputService outputService)
    {
        _errorService = errorService;
        output = outputService;

        foreach (WBUtil.GameType game in (WBUtil.GameType[])Enum.GetValues(typeof(WBUtil.GameType)))
        {
            ParamdefStorage[game] = new();
            NameStorage[game] = new();
        }
    }

    // Dictionary housing paramdefs for batched usage.
    public ConcurrentDictionary<WBUtil.GameType, ConcurrentDictionary<string, PARAMDEF>> ParamdefStorage { get; } =
        new();

    // Dictionary housing param row names for batched usage.
    public ConcurrentDictionary<WBUtil.GameType, ConcurrentDictionary<string, ConcurrentDictionary<int, string>>>
        NameStorage { get; } = new();

    public Dictionary<string, string> Ac6TentativeParamTypes { get; } = new();
    public ConcurrentDictionary<string, (WBUtil.GameType, ulong)> KnownGamePathsForParams { get; } = new();
    // PARAM and TAE processing use the Bloodborne definitions shipped with this build.
    public (WBUtil.GameType, ulong) DetermineGameType(string path, IGameService.GameDeterminationType type,
        WBUtil.GameType? game = null, ulong regVer = 0)
    {
        const WBUtil.GameType bloodborne = WBUtil.GameType.BB;
        if (game.HasValue && game != bloodborne)
            throw new GameUnsupportedException(game.Value);

        // Keep any explicit regulation version and use the latest definitions when it is zero.
        if (type is IGameService.GameDeterminationType.PARAM or IGameService.GameDeterminationType.PARAMBND)
        {
            lock (ParamdefStorage[bloodborne])
                PopulateParamdex(bloodborne);

            var knownPath = File.Exists(path) ? OSPath.GetDirectoryName(path)! : path;
            KnownGamePathsForParams.TryAdd(knownPath, (bloodborne, regVer));
        }

        return (bloodborne, regVer);
    }

    public void UnpackParamdex()
    {
        var paramdexPath = WBUtil.GetParamdexPath();
        var zipPath = WBUtil.GetExeLocation("Assets", "Paramdex.zip");

        if (!File.Exists(zipPath)) return;

        output.WriteError("");
        output.WriteError("Located Paramdex archive; replacing existing Paramdex.");
        if (Directory.Exists(paramdexPath))
            Directory.Delete(paramdexPath, true);
        try
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                if (!Directory.Exists(paramdexPath))
                    Directory.CreateDirectory(paramdexPath);
                output.WriteError("Extracting Paramdex archive. This is a one-time operation.");
                archive.ExtractToDirectory(paramdexPath, true);
            }

            File.Delete(zipPath);
            output.WriteError("Successfully extracted Paramdex archive.");
            output.WriteError("");
        }
        catch (Exception e)
        {
            _errorService.RegisterError(new WitchyError(
                @"A problem occurred while extracting the Paramdex archive. Please extract it manually in the ""Assets"" directory in the WitchyBND folder. Alternately, try re-downloading WitchyBND, as the download may have been corrupted."));
        }
    }

    public void PopulateParamdex(WBUtil.GameType game)
    {
        if (ParamdefStorage[game].Count > 0)
            return;

        var paramdexPath = WBUtil.GetParamdexPath();
        if (!Directory.Exists(paramdexPath))
            throw new DirectoryNotFoundException($"Could not locate Assets{Path.DirectorySeparatorChar}Paramdex folder.");

        var gameName = game.ToString();
        var paramdefPath = OSPath.Combine(paramdexPath, gameName, "Defs");

        if (!Directory.Exists(paramdefPath))
        {
            _errorService.RegisterError($"Paramdef path not found for {gameName}. Errors may occur.");
            return;
        }

        // Reading XML paramdefs
        foreach (string path in Directory.GetFiles(paramdefPath, "*.xml"))
        {
            PARAMDEF paramdef = PARAMDEF.XmlDeserialize(path, true);

            var dupes = paramdef.Fields.GroupBy(x => x.InternalName).Where(x => x.Count() > 1)
                .ToDictionary(x => x.Key, x => x.ToList());
            foreach (KeyValuePair<string, List<PARAMDEF.Field>> pair in dupes)
            {
                for (var i = 0; i < pair.Value.Count; i++)
                {
                    int offset = 0;
                    PARAMDEF.Field fieldDef = pair.Value[i];
                    var index = paramdef.Fields.IndexOf(fieldDef);
                    for (int j = 0; j < index; j++)
                    {
                        var prevDef = paramdef.Fields[j];
                        var type = WBUtil.TypeForParamDefType(prevDef.DisplayType, prevDef.ArrayLength > 1);
                        if (type == typeof(byte[]))
                        {
                            offset += prevDef.ArrayLength;
                        }
                        else
                            offset += Marshal.SizeOf(type);
                    }

                    fieldDef.InternalName += $"_offset{offset}";
                }
            }

            ParamdefStorage[game][paramdef.ParamType] = paramdef;
        }
    }

    private static readonly Dictionary<WBUtil.GameType, TAE.Template> templateDict = new();
    public void PopulateTAETemplates()
    {
        if (templateDict.Any()) return;
        foreach (var type in Enum.GetValues<WBUtil.GameType>().Except(new [] { WBUtil.GameType.AC6 }))
        {
            var path = WBUtil.GetAssetsPath("Templates", $"TAE.Template.{type}.xml");
            if (File.Exists(path))
                templateDict[type] = TAE.Template.ReadXMLFile(path);
        }
    }

    public TAE.Template GetTAETemplate(WBUtil.GameType game)
    {
        if (templateDict.ContainsKey(game)) return templateDict[game];
        PopulateTAETemplates();
        if (!templateDict.ContainsKey(game))
            throw new GameUnsupportedException(game);
        return templateDict[game];
    }

    public void PopulateNames(WBUtil.GameType game, string paramName)
    {
        if (NameStorage[game].ContainsKey(paramName) && NameStorage[game][paramName].Count > 0)
            return;

        var gameName = game.ToString();
        var namePath = OSPath.Combine(WBUtil.GetParamdexPath(OSPath.Combine(gameName, "Names", $"{paramName}.txt")));

        if (!File.Exists(namePath))
        {
            // Write something to the storage so the population process isn't repeated.
            NameStorage[game][paramName] = new ConcurrentDictionary<int, string>();
            NameStorage[game][paramName].TryAdd(-9000, string.Empty);
            // Quietly fail, it's just names after all.
            // Program.RegisterNotice($"Could not find names for {gameName} param {paramName} in Paramdex.");
            return;
        }

        var nameDict = new ConcurrentDictionary<int, string>();
        var names = File.ReadAllLines(namePath);
        foreach (string name in names)
        {
            var splitted = name.Trim().Split(' ', 2);
            if (splitted.Length != 2)
                continue;
            try
            {
                var result = nameDict.TryAdd(int.Parse(splitted[0]), splitted[1]);
                if (result == false)
                {
                    _errorService.RegisterNotice($"Paramdex: Duplicate name for ID {splitted[0]}");
                }
            }
            catch (Exception e)
            {
                throw new InvalidDataException($"There was something wrong with the Paramdex names at \"{name}\" in {OSPath.GetFileNameWithoutExtension(namePath)}",
                    e);
            }
        }

        NameStorage[game][paramName] = nameDict;
    }
}
