using CompMs.App.MsdialConsole.Parser;
using CompMs.App.MsdialConsole.Process.MoleculerNetworking;
using CompMs.App.MsdialConsole.Properties;
using CompMs.Common.Enum;
using CompMs.Common.Extension;
using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace CompMs.App.MsdialConsole.Process;

public static class MainProcess
{
    public static int CreateMsp4Model(string inputMspFile, string inputEdgeFile, string outputMspFile) {
        new MoleculerNetworkProcess().GetMsp4Model(inputMspFile, inputEdgeFile, outputMspFile);
        return 1;
    }

    private static readonly Dictionary<Command, string> _helpNotes = new Dictionary<Command, string>();

    /// <summary>
    /// The text printed after a command's standard help, or null when it has none.
    /// </summary>
    internal static string? HelpNotesFor(Command command) {
        return _helpNotes.TryGetValue(command, out var notes) ? notes : null;
    }

    /// <summary>
    /// Says, under a processing command's help, which file decides the run, what is written where,
    /// and where the full description is.
    /// </summary>
    /// <remarks>
    /// WHY THIS IS HERE. The published tutorial showed one command line, and readers could not tell
    /// from it or from this help when the mzTab-M file is written, or that the intermediates land
    /// beside the raw data whatever -o says. Every processing command writes
    /// AlignResult-&lt;timestamp&gt;.mzTab when alignment and its export switch are enabled;
    /// AnalysisFilesParser and AlignmentResultParser put the .dcl, .pai(2) and
    /// .arf(2) paths in the raw data folder.
    ///
    /// Not in the command's description, because the root help lists every command's description
    /// and these notes are too long for that list.
    /// </remarks>
    private static void AddProcessingHelpNotes(Command command, string peakFiles) {
        var mode = command.Name;
        _helpNotes[command] = string.Join(Environment.NewLine, new[] {
            "Method file:",
            "  The method file decides what is processed and exported. Write one that holds",
            "  the built-in defaults with",
            $"    MSDIALCUI template {mode} --ionmode Positive -o method.txt",
            "  A key the Console does not read is reported as having NO EFFECT, and what",
            "  happened to every key is written beside the method file as <name>.keys.json.",
            "  Check a method file without processing anything with",
            $"    MSDIALCUI validate {mode} -m method.txt",
            "",
            "Outputs:",
            "  In the output folder (-o):",
            $"    for each raw data file, {peakFiles};",
            "    when the run aligns (key 'Together with alignment', True by default),",
            "    the alignment exports, including AlignResult-<timestamp>.mzTab (mzTab-M);",
            "    with -p, Project-<timestamp>.mdproject, which the MS-DIAL 5 GUI opens.",
            "  When the run aligns, 'Export as mztabM format' controls mzTab-M output.",
            "  It defaults to True in a Console text method file; False suppresses .mzTab.",
            "",
            "  Beside the raw data files, whatever -o says: each file's intermediates (such as",
            "  .dcl and .pai2) and the alignment result (AlignResult-<timestamp>.arf2 and its",
            "  .dcl). The folder holding the raw data must be writable.",
            "",
            "Tutorial: https://systemsomicslab.github.io/msdial5tutorial/consoleapp.html",
            "",
        });
        if (mode == "lcms" || mode == "lcimms" || mode == "imms") {
            _helpNotes[command] += string.Join(Environment.NewLine, new[] {
                "Target mode:",
                "  -t / --target takes one finite positive m/z, not a list or a file.",
                "  Peaks are detected in its EIC using Mass slice width as the +/- tolerance",
                "  in Da. Per-target tolerances in a target-detection compound file are not used.",
                "  This is targeted peak detection, not post-detection library annotation.",
                "",
            });
        }
    }

    public static void SetGcmsCommand(Command root) {
        var cmd = new Command("gcms", "运行 GC-MS 数据处理");
        var inputOpt = new Option<FileSystemInfo>("--input", "-i") {
            Description = "包含原始数据文件的输入文件夹，或列出文件及元数据的 CSV 文件",
            Required = true,
        };
        var outputOpt = new Option<DirectoryInfo>("--output", "-o")
        {
            Description = "导出结果的输出文件夹（中间文件仍写入原始数据文件旁）",
            Required = true,
        };
        var methodOpt = new Option<FileInfo>("--method", "-m")
        {
            Description = "适用于当前处理模式的文本方法文件或二进制参数文件 (.mdparameter)",
            Required = true,
        };
        var projectOpt = new Option<bool>("--project", "-p") {
            Description = "同时生成可在 MS-DIAL 5 GUI 中打开的 .mdproject 项目文件"
        };
        cmd.Options.Add(inputOpt);
        cmd.Options.Add(outputOpt);
        cmd.Options.Add(methodOpt);
        cmd.Options.Add(projectOpt);
        inputOpt.Validators.Add(result => {
            var input = result.GetValueOrDefault<FileSystemInfo>();
            if (input is null || !input.Exists) {
                result.AddError("Input path does not exist.");
            }
        });
        outputOpt.Validators.Add(result => {
            var output = result.GetValueOrDefault<DirectoryInfo>();
            if (output is null || File.Exists(output.FullName)) {
                result.AddError("Output path cannot be a file.");
            }
        });
        methodOpt.Validators.Add(result => {
            var methodFile = result.GetValueOrDefault<FileInfo>();
            if (methodFile is null || !methodFile.Exists) {
                result.AddError("Method file does not exist.");
            }
        });
        cmd.SetAction(parseResult => {
            try {
                var input = parseResult.GetRequiredValue(inputOpt);
                var outputFolder = parseResult.GetRequiredValue(outputOpt);
                var methodFile = parseResult.GetRequiredValue(methodOpt);
                var isProjectStore = parseResult.GetValue(projectOpt);
                return new GcmsProcess().Run(input.FullName, outputFolder.FullName, methodFile.FullName, isProjectStore);
            }
            catch (Exception ex) {
                var msg = String.Format("{0} -- {1} -- {2}", ex.InnerException, ex.Message, ex.StackTrace);
                Console.WriteLine(msg);
                return 1;
            }
        });
        AddProcessingHelpNotes(cmd, "<file>.mdscan");
        root.Add(cmd);
    }

    /// <summary>
    /// --acquisitiontype: the acquisition type of every raw file when --input is a raw-data folder
    /// or file. An analysis-files CSV gives each file's type in its acquisition_type column
    /// instead, and the run refuses the option with a CSV (CommonProcess.SetAcquisitionTypes).
    /// </summary>
    private static Option<string> CreateAcquisitionTypeOption() {
        var option = new Option<string>("--acquisitiontype") {
            Description = "当 --input 为原始数据文件夹或文件时，指定所有原始文件的采集模式：DDA、SWATH 或 AIF。"
                + "Required then; an analysis-files CSV gives each file's type in its acquisition_type column instead",
        };
        option.Validators.Add(result => {
            if (!AnalysisFilesParser.TryReadAcquisitionType(result.Tokens.FirstOrDefault()?.Value, out _)) {
                result.AddError("Acquisition type must be DDA, SWATH or AIF.");
            }
        });
        return option;
    }

    private static AcquisitionType? ReadAcquisitionType(ParseResult parseResult, Option<string> option) {
        return AnalysisFilesParser.TryReadAcquisitionType(parseResult.GetValue(option), out var type) ? type : null;
    }

    private static Option<float> CreateTargetOption(bool supported = true) {
        var option = new Option<float>("--target", "-target", "-t") {
            Description = supported
                ? "Detect peaks at one target m/z. Mass slice width supplies the EIC tolerance in Da"
                : "Not supported for DI-MS; supplying this option is an error",
        };
        option.Validators.Add(result => {
            if (!supported) {
                result.AddError("Target mode is not implemented for DI-MS. Omit -t for full-spectrum detection.");
                return;
            }
            if (!float.TryParse(result.Tokens.FirstOrDefault()?.Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var mz)
                    || float.IsNaN(mz) || float.IsInfinity(mz) || mz <= 0f) {
                result.AddError("Target m/z must be one finite positive number.");
            }
        });
        return option;
    }

    public static void SetLcmsCommand(Command root) {
        var cmd = new Command("lcms", "运行 LC-MS 数据处理");
        var inputOpt = new Option<FileSystemInfo>("--input", "-i") {
            Description = "包含原始数据文件的输入文件夹，或列出文件及元数据的 CSV 文件",
            Required = true,
        };
        var outputOpt = new Option<DirectoryInfo>("--output", "-o")
        {
            Description = "导出结果的输出文件夹（中间文件仍写入原始数据文件旁）",
            Required = true,
        };
        var methodOpt = new Option<FileInfo>("--method", "-m")
        {
            Description = "适用于当前处理模式的文本方法文件或二进制参数文件 (.mdparameter)",
            Required = true,
        };
        var projectOpt = new Option<bool>("--project", "-p") {
            Description = "同时生成可在 MS-DIAL 5 GUI 中打开的 .mdproject 项目文件"
        };
        var targetOpt = CreateTargetOption();
        var acquisitionOpt = CreateAcquisitionTypeOption();
        inputOpt.Validators.Add(result => {
            var input = result.GetValueOrDefault<FileSystemInfo>();
            if (input is null || !input.Exists) {
                result.AddError("Input path does not exist.");
            }
        });
        outputOpt.Validators.Add(result => {
            var output = result.GetValueOrDefault<DirectoryInfo>();
            if (output is null || File.Exists(output.FullName)) {
                result.AddError("Output path cannot be a file.");
            }
        });
        methodOpt.Validators.Add(result => {
            var methodFile = result.GetValueOrDefault<FileInfo>();
            if (methodFile is null || !methodFile.Exists) {
                result.AddError("Method file does not exist.");
            }
        });
        cmd.Options.Add(inputOpt);
        cmd.Options.Add(outputOpt);
        cmd.Options.Add(methodOpt);
        cmd.Options.Add(projectOpt);
        cmd.Options.Add(targetOpt);
        cmd.Options.Add(acquisitionOpt);
        cmd.SetAction(parseResult => {
            try {
                var inputFolder = parseResult.GetRequiredValue(inputOpt);
                var outputFolder = parseResult.GetRequiredValue(outputOpt);
                var methodFile = parseResult.GetRequiredValue(methodOpt);
                var isProjectStore = parseResult.GetValue(projectOpt);
                var targetMz = parseResult.GetResult(targetOpt)?.GetValueOrDefault<float>() ?? -1f;
                return new LcmsProcess().Run(inputFolder.FullName, outputFolder.FullName, methodFile.FullName, isProjectStore, targetMz, ReadAcquisitionType(parseResult, acquisitionOpt));
            }
            catch (Exception ex) {
                var msg = String.Format("{0} -- {1} -- {2}", ex.InnerException, ex.Message, ex.StackTrace);
                Console.WriteLine(msg);
                return 1;
            }
        });
        AddProcessingHelpNotes(cmd, "<file>.mdpeak and <file>.mdmsp");
        root.Add(cmd);
    }


    public static void SetLcimmsCommand(Command root) {
        var cmd = new Command("lcimms", "运行 LC-IM-MS 数据处理");
        var inputOpt = new Option<FileSystemInfo>("--input", "-i") {
            Description = "包含原始数据文件的输入文件夹，或列出文件及元数据的 CSV 文件",
            Required = true,
        };
        var outputOpt = new Option<DirectoryInfo>("--output", "-o")
        {
            Description = "导出结果的输出文件夹（中间文件仍写入原始数据文件旁）",
            Required = true,
        };
        var methodOpt = new Option<FileInfo>("--method", "-m")
        {
            Description = "适用于当前处理模式的文本方法文件或二进制参数文件 (.mdparameter)",
            Required = true,
        };
        var projectOpt = new Option<bool>("--project", "-p") {
            Description = "同时生成可在 MS-DIAL 5 GUI 中打开的 .mdproject 项目文件"
        };
        var targetOpt = CreateTargetOption();
        var acquisitionOpt = CreateAcquisitionTypeOption();
        inputOpt.Validators.Add(result => {
            var input = result.GetValueOrDefault<FileSystemInfo>();
            if (input is null || !input.Exists) {
                result.AddError("Input path does not exist.");
            }
        });
        outputOpt.Validators.Add(result => {
            var output = result.GetValueOrDefault<DirectoryInfo>();
            if (output is null || File.Exists(output.FullName)) {
                result.AddError("Output path cannot be a file.");
            }
        });
        methodOpt.Validators.Add(result => {
            var methodFile = result.GetValueOrDefault<FileInfo>();
            if (methodFile is null || !methodFile.Exists) {
                result.AddError("Method file does not exist.");
            }
        });
        cmd.Options.Add(inputOpt);
        cmd.Options.Add(outputOpt);
        cmd.Options.Add(methodOpt);
        cmd.Options.Add(projectOpt);
        cmd.Options.Add(targetOpt);
        cmd.Options.Add(acquisitionOpt);
        cmd.SetAction(parseResult => {
            try {
                var inputFolder = parseResult.GetRequiredValue(inputOpt);
                var outputFolder = parseResult.GetRequiredValue(outputOpt);
                var methodFile = parseResult.GetRequiredValue(methodOpt);
                var isProjectStore = parseResult.GetValue(projectOpt);
                var targetMz = parseResult.GetResult(targetOpt)?.GetValueOrDefault<float>() ?? -1f;
                return new LcimmsProcess().Run(inputFolder.FullName, outputFolder.FullName, methodFile.FullName, isProjectStore, targetMz, ReadAcquisitionType(parseResult, acquisitionOpt));
            }
            catch (Exception ex) {
                var msg = String.Format("{0} -- {1} -- {2}", ex.InnerException, ex.Message, ex.StackTrace);
                Console.WriteLine(msg);
                return 1;
            }
        });
        AddProcessingHelpNotes(cmd, "<file>.mdpeak and <file>.mdmsp");
        root.Add(cmd);
    }

    public static void SetDimsCommand(Command root) {
        var cmd = new Command("dims", "运行 DI-MS 数据处理");
        var inputOpt = new Option<FileSystemInfo>("--input", "-i") {
            Description = "包含原始数据文件的输入文件夹，或列出文件及元数据的 CSV 文件",
            Required = true,
        };
        var outputOpt = new Option<DirectoryInfo>("--output", "-o")
        {
            Description = "导出结果的输出文件夹（中间文件仍写入原始数据文件旁）",
            Required = true,
        };
        var methodOpt = new Option<FileInfo>("--method", "-m")
        {
            Description = "适用于当前处理模式的文本方法文件或二进制参数文件 (.mdparameter)",
            Required = true,
        };
        var projectOpt = new Option<bool>("--project", "-p") {
            Description = "同时生成可在 MS-DIAL 5 GUI 中打开的 .mdproject 项目文件"
        };
        var targetOpt = CreateTargetOption(supported: false);
        var acquisitionOpt = CreateAcquisitionTypeOption();
        inputOpt.Validators.Add(result => {
            var input = result.GetValueOrDefault<FileSystemInfo>();
            if (input is null || !input.Exists) {
                result.AddError("Input path does not exist.");
            }
        });
        outputOpt.Validators.Add(result => {
            var output = result.GetValueOrDefault<DirectoryInfo>();
            if (output is null || File.Exists(output.FullName)) {
                result.AddError("Output path cannot be a file.");
            }
        });
        methodOpt.Validators.Add(result => {
            var methodFile = result.GetValueOrDefault<FileInfo>();
            if (methodFile is null || !methodFile.Exists) {
                result.AddError("Method file does not exist.");
            }
        });
        cmd.Options.Add(inputOpt);
        cmd.Options.Add(outputOpt);
        cmd.Options.Add(methodOpt);
        cmd.Options.Add(projectOpt);
        cmd.Options.Add(targetOpt);
        cmd.Options.Add(acquisitionOpt);
        cmd.SetAction(parseResult => {
            try {
                var inputFolder = parseResult.GetRequiredValue(inputOpt);
                var outputFolder = parseResult.GetRequiredValue(outputOpt);
                var methodFile = parseResult.GetRequiredValue(methodOpt);
                var isProjectStore = parseResult.GetValue(projectOpt);
                var targetMz = parseResult.GetResult(targetOpt)?.GetValueOrDefault<float>() ?? -1f;
                return new DimsProcess().Run(inputFolder.FullName, outputFolder.FullName, methodFile.FullName, isProjectStore, targetMz, ReadAcquisitionType(parseResult, acquisitionOpt));
            }
            catch (Exception ex) {
                var msg = String.Format("{0} -- {1} -- {2}", ex.InnerException, ex.Message, ex.StackTrace);
                Console.WriteLine(msg);
                return 1;
            }
        });
        AddProcessingHelpNotes(cmd, "<file>.mdpeak and <file>.mdmsp");
        root.Add(cmd);
    }

    public static void SetImmsCommand(Command root) {
        var cmd = new Command("imms", "运行 IM-MS（离子淌度质谱）数据处理");
        var inputOpt = new Option<FileSystemInfo>("--input", "-i") {
            Description = "包含原始数据文件的输入文件夹，或列出文件及元数据的 CSV 文件",
            Required = true,
        };
        var outputOpt = new Option<DirectoryInfo>("--output", "-o")
        {
            Description = "导出结果的输出文件夹（中间文件仍写入原始数据文件旁）",
            Required = true,
        };
        var methodOpt = new Option<FileInfo>("--method", "-m")
        {
            Description = "适用于当前处理模式的文本方法文件或二进制参数文件 (.mdparameter)",
            Required = true,
        };
        var projectOpt = new Option<bool>("--project", "-p") {
            Description = "同时生成可在 MS-DIAL 5 GUI 中打开的 .mdproject 项目文件"
        };
        var targetOpt = CreateTargetOption();
        var acquisitionOpt = CreateAcquisitionTypeOption();
        inputOpt.Validators.Add(result => {
            var input = result.GetValueOrDefault<FileSystemInfo>();
            if (input is null || !input.Exists) {
                result.AddError("Input path does not exist.");
            }
        });
        outputOpt.Validators.Add(result => {
            var output = result.GetValueOrDefault<DirectoryInfo>();
            if (output is null || File.Exists(output.FullName)) {
                result.AddError("Output path cannot be a file.");
            }
        });
        methodOpt.Validators.Add(result => {
            var methodFile = result.GetValueOrDefault<FileInfo>();
            if (methodFile is null || !methodFile.Exists) {
                result.AddError("Method file does not exist.");
            }
        });
        cmd.Options.Add(inputOpt);
        cmd.Options.Add(outputOpt);
        cmd.Options.Add(methodOpt);
        cmd.Options.Add(projectOpt);
        cmd.Options.Add(targetOpt);
        cmd.Options.Add(acquisitionOpt);
        cmd.SetAction(parseResult => {
            try {
                var inputFolder = parseResult.GetRequiredValue(inputOpt);
                var outputFolder = parseResult.GetRequiredValue(outputOpt);
                var methodFile = parseResult.GetRequiredValue(methodOpt);
                var isProjectStore = parseResult.GetValue(projectOpt);
                var targetMz = parseResult.GetResult(targetOpt)?.GetValueOrDefault<float>() ?? -1f;
                return new ImmsProcess().Run(inputFolder.FullName, outputFolder.FullName, methodFile.FullName, isProjectStore, targetMz, ReadAcquisitionType(parseResult, acquisitionOpt));
            }
            catch (Exception ex) {
                var msg = String.Format("{0} -- {1} -- {2}", ex.InnerException, ex.Message, ex.StackTrace);
                Console.WriteLine(msg);
                return 1;
            }
        });
        AddProcessingHelpNotes(cmd, "<file>.mdpeak and <file>.mdmsp");
        root.Add(cmd);
    }

    public static void SetMsnCommand(Command root) {
        var cmd = new Command("msn", "运行分子网络数据处理");
        var inputOpt = new Option<string>("--input", "-i")
        {
            Description = "输入文件夹或文件，支持 .msp、.mddata、.pai、.pai2、.arf 和 .arf2。",
            Required = true,
        };
        var outputOpt = new Option<string>("--output", "-o")
        {
            Description = "用于保存结果的输出文件夹或单个结果文件",
            Required = true,
        };
        var methodOpt = new Option<FileInfo>("--method", "-m")
        {
            Description = "保存处理参数的方法文件",
            Required = true,
        };
        var targetFileOpt = new Option<FileInfo>("--targetFile", "-t")
        {
            Description = "可选的用于映射输入化合物的目标 MSP 谱库文件。",
        };
        var spectrumFileOpt = new Option<FileInfo>("--spectrum", "-s")
        {
            Description = "二进制峰列表输入关联的 MS/MS 谱图文件，支持 .dcl。",
        };
        var analysisFileOpt = new Option<string>("--analysis-file")
        {
            Description = ".mddata 输入对应的分析文件名；同时指定时优先于 --alignment。",
        };
        var alignmentOpt = new Option<bool>("--alignment")
        {
            Description = "对 .mddata 输入使用项目的峰对齐结果；指定 --analysis-file 时忽略。",
            DefaultValueFactory = _ => true,
        };
        var ionmodeOpt = new Option<string>("--ionmode", "-ionmode")
        {
            Description = "MS/MS 数据处理的离子模式，有效选项为 'Positive' 或 'Negative'。",
            DefaultValueFactory = _ => "Positive",
        };
        var overwriteOpt = new Option<bool>("--overwrite", "-overwrite")
        {
            Description = "允许覆盖已有输出文件，默认 false。",
            DefaultValueFactory = _ => false,
        };
        var allEdgeExportOpt = new Option<bool>("--all-edge-export", "-a")
        {
            Description = "导出分子网络中的所有边。[默认: false]",
            DefaultValueFactory = _ => false,
        };
        var formatOpt = new Option<string>("--format")
        {
            Description = "输出格式：v1（默认：ID、ID、得分）或 v2（元数据行、记录 ID 列、每个核函数对应一列得分与匹配峰数）。",
            DefaultValueFactory = _ => "v1",
        };
        var allPairsOpt = new Option<bool>("--all-pairs")
        {
            Description = "仅 v2：写入所有已打分峰对，忽略 MinimumPeakMatch 与相似度阈值；MaxPrecursorDifference 仍生效。",
        };
        var kernelsOpt = new Option<string>("--kernels")
        {
            Description = "仅 v2：逗号分隔的相似度核函数（ModifiedCosine, ModDotLegacy, Bonanza, All），首个为主核函数。默认使用方法文件中的 MsmsSimilarityCalc。",
        };
        var redactOpt = new Option<string>("--redact-identity")
        {
            Description = "仅 v2：清空查询端 (query)、目标端 (target)、两端 (both) 或均不清空 (none) 的名称、InChIKey 和数据库 ID；自比对模式下任意值都会清空两端。",
            DefaultValueFactory = _ => "none",
        };
        var threadsOpt = new Option<int>("--threads")
        {
            Description = "仅 v2：并行计算查询块的线程数。任意取值下输出结果完全一致。",
            DefaultValueFactory = _ => 1,
        };
        var helpOpt = root.Options.OfType<HelpOption>().Single();
        inputOpt.Validators.Add(result => {
            var input = result.GetValueOrDefault<string>();
            if (string.IsNullOrEmpty(input) || (!File.Exists(input) && !Directory.Exists(input))) {
                result.AddError("Input path does not exist.");
            }
        });
        methodOpt.Validators.Add(result => {
            var methodFile = result.GetValueOrDefault<FileInfo>();
            if (methodFile is null || !methodFile.Exists) {
                result.AddError("Method file does not exist.");
            }
        });
        cmd.Options.Add(inputOpt);
        cmd.Options.Add(outputOpt);
        cmd.Options.Add(methodOpt);
        cmd.Options.Add(targetFileOpt);
        cmd.Options.Add(spectrumFileOpt);
        cmd.Options.Add(analysisFileOpt);
        cmd.Options.Add(alignmentOpt);
        cmd.Options.Add(ionmodeOpt);
        cmd.Options.Add(overwriteOpt);
        cmd.Options.Add(allEdgeExportOpt);
        cmd.Options.Add(formatOpt);
        cmd.Options.Add(allPairsOpt);
        cmd.Options.Add(kernelsOpt);
        cmd.Options.Add(redactOpt);
        cmd.Options.Add(threadsOpt);
        cmd.Validators.Add(result => {
            if (result.GetResult(helpOpt) is not null) {
                return;
            }

            var input = result.GetRequiredValue(inputOpt);
            var output = result.GetRequiredValue(outputOpt);

            if (!Directory.Exists(input) && !File.Exists(input)) {
                result.AddError("Input path does not exist.");
            }
            if (Directory.Exists(input) && File.Exists(output)) {
                result.AddError("Output path cannot be a file when input is a directory.");
            }
            if (File.Exists(input) && Directory.Exists(output)) {
                result.AddError("Output path cannot be a directory when input is a file.");
            }
        });
        ionmodeOpt.Validators.Add(result => {
            var value = result.GetValueOrDefault<string>();
            if (value is not ("Positive" or "Negative")) {
                result.AddError("Ion mode must be Positive or Negative.");
            }
        });
        cmd.SetAction(parseResult => {
            try {
                var input = Path.GetFullPath(parseResult.GetRequiredValue(inputOpt));
                var output = Path.GetFullPath(parseResult.GetRequiredValue(outputOpt));
                var methodFile = parseResult.GetRequiredValue(methodOpt);
                var targetFile = parseResult.GetValue(targetFileOpt);
                var spectrumFile = parseResult.GetValue(spectrumFileOpt);
                var analysisFileName = parseResult.GetValue(analysisFileOpt);
                var alignment = parseResult.GetValue(alignmentOpt);
                var ionmode = parseResult.GetRequiredValue(ionmodeOpt);
                var overwrite = parseResult.GetValue(overwriteOpt);
                var allEdgeExport = parseResult.GetValue(allEdgeExportOpt);
                var v2 = ReadMsnV2Options(parseResult.GetValue(formatOpt), parseResult.GetValue(allPairsOpt),
                    parseResult.GetValue(kernelsOpt), parseResult.GetValue(redactOpt), parseResult.GetValue(threadsOpt));
                if (v2 is not null && Directory.Exists(input)) {
                    throw new MsnUsageException("--format v2 takes a single input file, not an input folder.");
                }

                // A target the run cannot use must stop it: networking the input against itself
                // instead would write a plausible file that answers a different question.
                if (targetFile is not null) {
                    if (!targetFile.Exists) {
                        Console.Error.WriteLine($"The --targetFile {targetFile.FullName} does not exist.");
                        return MsnExitCode.UnusableInput;
                    }
                    if (Directory.Exists(input)) {
                        Console.Error.WriteLine("--targetFile 仅适用于单个 MSP 输入文件，不可与输入文件夹共用。");
                        return MsnExitCode.UnusableInput;
                    }
                }

                if (Directory.Exists(input)) {
                    if (allEdgeExport){
                        return new MoleculerNetworkProcess().Run4AllEdgeGeneration(input, output, methodFile.FullName, ionmode, overwrite);
                    }
                    else
                        return new MoleculerNetworkProcess().Run(input, output, methodFile.FullName, ionmode, overwrite);
                }
                else {
                    var isProject = Path.GetExtension(input).Equals(".mddata", StringComparison.OrdinalIgnoreCase);
                    var binaryInput = Path.GetExtension(input).Equals(".pai", StringComparison.OrdinalIgnoreCase)
                        || Path.GetExtension(input).Equals(".pai2", StringComparison.OrdinalIgnoreCase)
                        || Path.GetExtension(input).Equals(".arf", StringComparison.OrdinalIgnoreCase)
                        || Path.GetExtension(input).Equals(".arf2", StringComparison.OrdinalIgnoreCase);
                    if ((isProject || binaryInput) && targetFile is not null) {
                        Console.Error.WriteLine("--targetFile 仅适用于 MSP 输入文件。");
                        return MsnExitCode.UnusableInput;
                    }
                    if (isProject) {
                        return new MoleculerNetworkProcess().Run4Project(input, output, methodFile.FullName, ionmode, alignment, analysisFileName, v2);
                    }
                    if (binaryInput) {
                        if (spectrumFile is null || !spectrumFile.Exists) {
                            Console.Error.WriteLine(spectrumFile is null
                                ? "二进制峰列表输入需要提供 --spectrum 文件 (.dcl)。"
                                : $"The --spectrum file {spectrumFile.FullName} does not exist.");
                            return MsnExitCode.UnusableInput;
                        }
                        return new MoleculerNetworkProcess().Run4Binary(input, spectrumFile.FullName, output, methodFile.FullName, ionmode, v2);
                    }
                    if (spectrumFile != null) {
                        Console.Error.WriteLine("--spectrum 仅用于 .pai、.pai2、.arf 或 .arf2 输入。");
                        return MsnExitCode.UnusableInput;
                    }
                    if (v2 is not null) {
                        return new MoleculerNetworkProcess().RunV2(input, targetFile?.FullName, output, methodFile.FullName, ionmode, v2);
                    }
                    if (targetFile != null) {
                        return new MoleculerNetworkProcess().Map2TargetFile(targetFile.FullName, input, methodFile.FullName, output, ionmode);
                    }
                    else {
                        return new MoleculerNetworkProcess().Run4Onefile(input, output, methodFile.FullName, ionmode);
                    }
                }
            }
            catch (MethodFileException ex) {
                Console.Error.WriteLine(ex.Message);
                return MsnExitCode.UnusableInput;
            }
            catch (MsnUsageException ex) {
                Console.Error.WriteLine(ex.Message);
                return MsnExitCode.UnusableInput;
            }
            catch (Exception ex) {
                var msg = String.Format("{0} -- {1} -- {2}", ex.InnerException, ex.Message, ex.StackTrace);
                Console.Error.WriteLine(msg);
                return MsnExitCode.Failure;
            }
        });

        root.Add(cmd);
    }

    /// <summary>
    /// The v2 options, or null for v1. Options that only v2 has are refused with v1, rather than
    /// ignored.
    /// </summary>
    internal static MsnV2Options? ReadMsnV2Options(string? format, bool allPairs, string? kernels, string? redact, int threads) {
        var isV2 = string.Equals(format, "v2", StringComparison.OrdinalIgnoreCase);
        if (!isV2 && !string.Equals(format ?? "v1", "v1", StringComparison.OrdinalIgnoreCase)) {
            throw new MsnUsageException($"Unknown --format '{format}'. Use v1 or v2.");
        }
        if (!Enum.TryParse<MsnRedaction>(redact ?? "none", ignoreCase: true, out var redaction)
            || !Enum.IsDefined(typeof(MsnRedaction), redaction)
            || (redact ?? "none").Any(char.IsDigit)) {
            throw new MsnUsageException($"Unknown --redact-identity '{redact}'. Use none, query, target or both.");
        }
        if (!isV2) {
            if (allPairs || !string.IsNullOrEmpty(kernels) || redaction != MsnRedaction.None || threads != 1) {
                throw new MsnUsageException("--all-pairs, --kernels, --redact-identity and --threads are used only with --format v2.");
            }
            return null;
        }
        if (threads < 1) {
            throw new MsnUsageException("--threads must be at least 1.");
        }
        List<MsmsSimilarityCalc>? calcs = null;
        if (!string.IsNullOrWhiteSpace(kernels)) {
            calcs = new List<MsmsSimilarityCalc>();
            foreach (var name in kernels!.Split(',')) {
                var outcome = ConfigParser.SimilarityCalc(name, calcs.Add);
                if (!outcome.IsApplied) {
                    throw new MsnUsageException($"Unknown kernel '{name.Trim()}' in --kernels. Use {string.Join(", ", Enum.GetNames(typeof(MsmsSimilarityCalc)))}.");
                }
            }
        }
        return new MsnV2Options { AllPairs = allPairs, Kernels = calcs, Redaction = redaction, Threads = threads, };
    }

    private const string ValidateCommandName = "validate";

    /// <summary>
    /// Check a method file without processing anything (<see cref="MethodFileValidation"/>).
    /// </summary>
    /// <remarks>
    /// The mode is checked in the action rather than by a validator, and the method file's
    /// existence too, so that both end with exit code 2: a parse error ends with 1, which for this
    /// command means "would start, with warnings". The parse errors left -- a missing --method, an
    /// unknown option -- are given 2 by <see cref="InvokeAsync"/>.
    /// </remarks>
    public static void SetValidateCommand(Command root) {
        var cmd = new Command(ValidateCommandName, "按处理命令的方式校验方法文件，不执行实际数据处理");
        var mode = new Argument<string>("mode") {
            Description = "该方法文件对应的子命令: " + string.Join(", ", MethodFileValidation.Modes),
        };
        var methodOpt = new Option<FileInfo>("--method", "-m") {
            Description = "文本方法文件或二进制参数文件 (.mdparameter)",
            Required = true,
        };
        var output = new Option<FileInfo>("--output", "-o") {
            Description = "写入键名记录 (msdial-method-file-keys.v1) 的文件路径；若文件已存在将被覆盖。不指定时不写入记录，且保留方法文件旁原有的 <name>.keys.json",
        };
        cmd.Arguments.Add(mode);
        cmd.Options.Add(methodOpt);
        cmd.Options.Add(output);
        cmd.SetAction(parseResult => {
            try {
                return MethodFileValidation.Validate(
                    parseResult.GetRequiredValue(mode),
                    parseResult.GetRequiredValue(methodOpt).FullName,
                    parseResult.GetValue(output)?.FullName);
            }
            catch (Exception ex) {
                // The parser's own handler would end with 1, which here means "would start".
                Console.Error.WriteLine($"The method file could not be checked: {ex.Message}");
                return MethodFileValidation.WouldBeRefused;
            }
        });
        _helpNotes[cmd] = MethodFileValidation.HelpNotes;
        root.Subcommands.Add(cmd);
    }

    /// <summary>
    /// Run the command line, as <see cref="ParseResult.InvokeAsync"/> does, except that a validate
    /// command line that cannot be parsed ends with exit code 2, not the parser's 1.
    /// </summary>
    internal static Task<int> InvokeAsync(ParseResult parseResult) {
        if (parseResult.Action is ParseErrorAction && parseResult.CommandResult.Command.Name == ValidateCommandName) {
            parseResult.Invoke();
            return Task.FromResult(MethodFileValidation.WouldBeRefused);
        }
        return parseResult.InvokeAsync();
    }

    /// <summary>
    /// Write a method file for one processing mode, holding the built-in defaults.
    /// </summary>
    /// <remarks>
    /// Written to standard output unless --output is given, so it can be piped or redirected. An
    /// existing file is not replaced without --force: the file most likely to be named is the method
    /// file somebody has already edited.
    /// </remarks>
    public static void SetTemplateCommand(Command root) {
        var cmd = new Command("template", "输出指定处理模式的默认方法文件模板");
        var modes = Enum.GetValues(typeof(MethodFileMode)).Cast<MethodFileMode>()
            .ToDictionary(MethodFileTemplate.CommandName, StringComparer.OrdinalIgnoreCase);
        var mode = new Argument<string>("mode") {
            Description = "该方法文件对应的子命令: " + string.Join(", ", modes.Keys),
        };
        // Not AcceptOnlyFromAmong: it compares case-sensitively, and "LCMS" names the same command.
        mode.Validators.Add(result => {
            var value = result.GetValueOrDefault<string>();
            if (value is null || !modes.ContainsKey(value)) {
                result.AddError($"Unknown mode '{value}'. Use one of: {string.Join(", ", modes.Keys)}.");
            }
        });
        var output = new Option<FileInfo>("--output", "-o") {
            Description = "模板输出文件路径；省略时输出至标准输出",
        };
        var force = new Option<bool>("--force", "-f") {
            Description = "若输出文件已存在则覆盖",
        };
        var ionMode = new Option<IonMode>("--ionmode") {
            Description = "正离子 (Positive) 或负离子 (Negative)，检索的加合离子随之确定（[M+H]+ 或 [M-H]-）",
            DefaultValueFactory = _ => IonMode.Positive,
        };
        // IonMode also has Both, and the enum parser takes any number. The method-file reader
        // understands neither, so a template holding one would run as Positive without saying so.
        ionMode.Validators.Add(result => {
            var value = result.GetValueOrDefault<IonMode>();
            if (value != IonMode.Positive && value != IonMode.Negative) {
                result.AddError("--ionmode must be Positive or Negative.");
            }
        });
        cmd.Arguments.Add(mode);
        cmd.Options.Add(output);
        cmd.Options.Add(force);
        cmd.Options.Add(ionMode);
        cmd.SetAction(parseResult => {
            var text = MethodFileTemplate.Create(modes[parseResult.GetRequiredValue(mode)], parseResult.GetValue(ionMode));
            var file = parseResult.GetValue(output);
            if (file is null) {
                Console.Out.Write(text);
                return 0;
            }
            if (file.Exists && !parseResult.GetValue(force)) {
                Console.Error.WriteLine($"{file.FullName} already exists. Use --force to replace it.");
                return 1;
            }
            try {
                file.Directory?.Create();
                File.WriteAllText(file.FullName, text, new System.Text.UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
                Console.Error.WriteLine($"The template could not be written to {file.FullName}: {ex.Message}");
                return 1;
            }
            Console.WriteLine($"Method file template written to {file.FullName}");
            return 0;
        });
        root.Subcommands.Add(cmd);
    }

    public static void SetNormalizeCommand(Command root) {
        var cmd = new Command(
            "normalize",
            "使用内标对峰对齐结果进行归一化并导出矩阵");
        var input = new Option<FileInfo>("--input", "-i") { Required = true };
        input.Description = "包含待归一化峰对齐结果的 MS-DIAL 项目文件";
        var standards = new Option<FileInfo>("--standards", "-s") { Required = true };
        standards.Description = "内标表：StandardName, TargetClass, Concentration，以及可选列 PeakID、AssignName（为 true 时将 PeakID 处峰以 StandardName 作为内标导出并清除原注释；若该峰当前不叫此名，则需同时指定 --allow-mismatched-peak-ids）、DilutionRate、MolecularWeight";
        var output = new Option<DirectoryInfo>("--output", "-o") { Required = true };
        output.Description = "用于写入原始和归一化峰对齐矩阵的输出目录";
        var unit = new Option<IonAbundanceUnit>("--unit", "-u") {
            DefaultValueFactory = _ => IonAbundanceUnit.NormalizedByInternalStandardPeakHeight,
        };
        unit.Description = "归一化丰度单位，例如 pmol_per_microL_plasma";
        var alignment = new Option<int>("--alignment") { DefaultValueFactory = _ => 0 };
        alignment.Description = "项目中峰对齐结果的索引";
        var dilution = new Option<bool>("--apply-dilution-factor", "-d");
        dilution.Description = "归一化后将各文件的归一化数值乘以其稀释倍数";
        var allowUnresolved = new Option<bool>("--allow-unresolved-standards");
        allowUnresolved.Description = "当未找到内标时继续运行，未被其他内标定量的类别将不输出浓度";
        var allowMismatched = new Option<bool>("--allow-mismatched-peak-ids");
        allowMismatched.Description = "当内标的对齐 ID 指向其他化合物或为空时继续运行；使用 AssignName 重命名峰时需要此项";
        var peakIdsOnly = new Option<bool>("--peak-ids-only");
        peakIdsOnly.Description = "仅通过 PeakID 匹配每个内标：缺少 PeakID 或不在对齐结果中的内标将视为未解析，不会按名称查找";
        cmd.Options.Add(input);
        cmd.Options.Add(standards);
        cmd.Options.Add(output);
        cmd.Options.Add(unit);
        cmd.Options.Add(alignment);
        cmd.Options.Add(dilution);
        cmd.Options.Add(allowUnresolved);
        cmd.Options.Add(allowMismatched);
        cmd.Options.Add(peakIdsOnly);
        cmd.SetAction(parseResult => new NormalizationProcess().Run(
            parseResult.GetRequiredValue(input),
            parseResult.GetRequiredValue(standards),
            parseResult.GetRequiredValue(output),
            parseResult.GetValue(unit),
            parseResult.GetValue(alignment),
            parseResult.GetValue(dilution),
            parseResult.GetValue(allowUnresolved),
            parseResult.GetValue(allowMismatched),
            parseResult.GetValue(peakIdsOnly)));
        root.Subcommands.Add(cmd);
    }

    public static void SetEicCommand(Command root) {
        var eic = new Command("eic", "导出提取离子流色谱图 (EIC)");
        var raw = new Command("raw", "从原始数据文件导出 EIC");
        var rawInput = new Option<FileInfo>("--input", "-i") { Required = true };
        var rawOutput = new Option<FileInfo>("--output", "-o") { Required = true };
        var targets = new Option<double[]>("--target", "-target") { Required = true };
        targets.Arity = ArgumentArity.OneOrMore;
        var acquisitionType = new Option<AcquisitionType>("--acquisitiontype") { DefaultValueFactory = _ => AcquisitionType.DDA };
        raw.Options.Add(rawInput);
        raw.Options.Add(rawOutput);
        raw.Options.Add(targets);
        raw.Options.Add(acquisitionType);
        raw.SetAction(parseResult => {
            return new EicProcess().RunRaw(
                parseResult.GetRequiredValue(rawInput),
                parseResult.GetRequiredValue(rawOutput),
                parseResult.GetRequiredValue(targets),
                parseResult.GetValue(acquisitionType));
        });

        var project = new Command("project", "从 MS-DIAL 项目导出 EIC");
        var projectInput = new Option<FileInfo>("--input", "-i") { Required = true };
        var projectOutput = new Option<FileInfo>("--output", "-o") { Required = true };
        var format = new Option<string>("--format") { DefaultValueFactory = _ => "json" };
        project.Options.Add(projectInput);
        project.Options.Add(projectOutput);
        project.Options.Add(format);
        project.SetAction(parseResult => new EicProcess().RunProject(
            parseResult.GetRequiredValue(projectInput),
            parseResult.GetRequiredValue(projectOutput),
            parseResult.GetRequiredValue(format)));

        eic.Subcommands.Add(raw);
        eic.Subcommands.Add(project);
        root.Subcommands.Add(eic);
    }

    public static void SetRtCorrectionCommand(Command root) {
        root.Subcommands.Add(CreateRtCorrectionCommand(hidden: false));

        // Keep the pre-release command path working without advertising it in help.
        var eic = root.Subcommands.FirstOrDefault(command => command.Name == "eic");
        eic?.Subcommands.Add(CreateRtCorrectionCommand(hidden: true));
    }

    private static Command CreateRtCorrectionCommand(bool hidden) {
        var rtCorrection = new Command(
            "rtcorrection",
            "准备保留时间校正锚点 EIC 及校正曲线") {
            Hidden = hidden,
        };
        var rtInputs = new Option<FileSystemInfo[]>("--input", "-i") { Required = true };
        rtInputs.Arity = ArgumentArity.OneOrMore;
        rtInputs.Description = "原始数据文件、厂商数据目录或包含原始数据的文件夹";
        var rtLibrary = new Option<FileInfo>("--library") {
            Description = "包含保留时间校正锚点的 MS-DIAL 文本谱库",
            Required = true,
        };
        var rtOutput = new Option<FileInfo>("--output", "-o") {
            Description = "输出包含锚点 EIC 与校正后保留时间的 CSV 文件",
            Required = true,
        };
        var rtMethod = new Option<FileInfo?>("--method", "-m") {
            Description = "可选的 MS-DIAL LC-MS 参数文件",
        };
        var rtSelection = new Option<FileInfo?>("--selection") {
            Description = "可选的已审核锚点峰选择 TSV 文件",
        };
        var rtIonMode = new Option<IonMode>("--ionmode") {
            Description = "用于提取锚点 EIC 的离子模式",
            DefaultValueFactory = _ => IonMode.Positive,
        };
        var rtAcquisitionType = new Option<AcquisitionType>("--acquisitiontype") {
            Description = "输入数据的采集模式",
            DefaultValueFactory = _ => AcquisitionType.DDA,
        };
        rtCorrection.Options.Add(rtInputs);
        rtCorrection.Options.Add(rtLibrary);
        rtCorrection.Options.Add(rtOutput);
        rtCorrection.Options.Add(rtMethod);
        rtCorrection.Options.Add(rtSelection);
        rtCorrection.Options.Add(rtIonMode);
        rtCorrection.Options.Add(rtAcquisitionType);
        rtCorrection.SetAction(parseResult => new RtCorrectionProcess().Run(
            parseResult.GetRequiredValue(rtInputs),
            parseResult.GetRequiredValue(rtLibrary),
            parseResult.GetRequiredValue(rtOutput),
            parseResult.GetValue(rtMethod),
            parseResult.GetValue(rtSelection),
            parseResult.GetValue(rtIonMode),
            parseResult.GetValue(rtAcquisitionType)));

        return rtCorrection;
    }

    public static void SetImageGenerationCommand(Command root) {
        var imagegen = new Command("imagegen", "从 MS-DIAL 项目生成成像输出");
        var input = new Option<FileInfo>("--input", "-i") {
            Description = "包含成像分析结果的 MS-DIAL 项目文件",
            Required = true,
        };
        imagegen.Options.Add(input);
        imagegen.SetAction(async (parseResult, token) => {
            try {
                await new ImageGenerationProcess().RunAsync(parseResult.GetRequiredValue(input).FullName, token).ConfigureAwait(false);
                return 0;
            }
            catch (OperationCanceledException) {
                Console.WriteLine("已取消。");
                return 1;
            }
            catch (Exception ex) {
                var msg = String.Format("{0} -- {1} -- {2}", ex.InnerException, ex.Message, ex.StackTrace);
                Console.WriteLine(msg);
                return 1;
            }
        });
        root.Subcommands.Add(imagegen);
    }

}
