using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Riken.Metabolomics.MsfinderConsoleApp.Process {

    public sealed class MainProcess {
        private MainProcess() { }

        public static int Run(string[] args) {
            if (args.Length == 5) return annotatorRun(args);
            if (args.Length == 0) return argsError();
            if (args.Length != 7) return argsError();


            var inputFolder = string.Empty;
            var methodFile = string.Empty;
            var outputFolder = string.Empty;
            for (int i = 1; i < args.Length - 1; i++) {
                if (args[i] == "-i") inputFolder = args[i + 1];
                else if (args[i] == "-m") methodFile = args[i + 1];
                else if (args[i] == "-o") outputFolder = args[i + 1];
            }
            if (inputFolder == string.Empty || methodFile == string.Empty || outputFolder == string.Empty)
                return argsError();

            var analysisType = args[0];
            switch (analysisType) {
                case "predict":
                    return predictProcess(inputFolder, methodFile, outputFolder);
                case "mssearch":
                    return mssearchProcess(inputFolder, methodFile, outputFolder);
                case "diagrules":
                    return new DiagrulesProcess().Run(inputFolder, methodFile, outputFolder);
                default:
                    Console.WriteLine("无效的分析类型。有效选项为: 'predict'、'mssearch'");
                    return -1;
            }
        }

       
       
        private static int annotatorRun(string[] args) {
            if (args[0] != "generate" && args[0] != "annotate") {
                Console.Error.WriteLine("错误: 第一个参数必须为 'generate' 或 'annotate'");
                return -1;
            }
            var method = args[0];
            if (method == "generate") {
                return generateProcess(args);
            }
            else if (method == "annotate") {
                return annotateProcess(args);
            }
            else {
                return -1;
            }
        }

        private static int generateProcess(string[] args) {
            var filepath = string.Empty;
            var output = string.Empty;
            for (int i = 1; i < args.Length - 1; i++) {
                if (args[i] == "-i") filepath = args[i + 1];
                else if (args[i] == "-o") output = args[i + 1];
            }
            if (filepath == string.Empty || output == string.Empty)
                return argsGeneratorError();
            return new FragmentGeneratorProcess().Run(filepath, output);
        }

       
        private static int annotateProcess(string[] args) {
            var inputFolder = string.Empty;
            var methodFile = string.Empty;
            for (int i = 1; i < args.Length - 1; i++) {
                if (args[i] == "-i") inputFolder = args[i + 1];
                else if (args[i] == "-m") methodFile = args[i + 1];
            }
            if (inputFolder == string.Empty || methodFile == string.Empty)
                return argsAnnotatorError();
            return new AnnotateProcess().Run(inputFolder, methodFile);
        }


        private static int mssearchProcess(string inputFolder,  string methodFile, string outputfolder) {
            return new MsSearchProcess().Run(inputFolder, methodFile, outputfolder);
        }

        private static int predictProcess(string inputFolder, string methodFile, string outputfolder) {
            return new PredictProcess().Run(inputFolder, methodFile, outputfolder);
        }

        /// <summary>
        /// Shows console application usage help
        /// </summary>
        /// <returns>error code -1</returns>
        private static int argsError() {
            var error = @"MS-FINDER 命令行版需要以下参数：" + "\r\n" +
                        @"          MsfinderConsoleApp <analysisType> -i <input folder> -o <output folder> -m <method file>" + "\r\n" +
                        @"                      其中: <analysisType> 为 mssearch、predict、annotate、generate 之一	(必选)" + "\r\n" +
                        @"                             mssearch 和 predict 子命令参数如下：" + "\r\n" +
                        @"                             <input folder/input file> 为包含待处理 MAT/MSP 文件的文件夹，" + "\r\n" +
                        @"                             或为包含 MAT/MSP 文件文件夹路径列表的文件路径 (必选)" + "\r\n" +
                        @"                             <method file>	保存处理参数的方法文件	(必选)" + "\r\n" +
                        @"                             <output folder>  保存结果的输出文件夹	(必选)" + "\r\n" + "\r\n" +
                        @"                             annotate 子命令参数如下：" + "\r\n" +
                        @"                             <input folder/input file> 为包含待处理 MAT/MSP 文件的文件夹，" + "\r\n" +
                        @"                             或为包含 MAT/MSP 文件文件夹路径列表的文件路径 (必选)" + "\r\n" +
                        @"                             <method file>	保存处理参数的方法文件	(必选)" + "\r\n" + 
                        @"                             示例: MsfinderConsoleApp annotate -i <input folder> -m <method file>" + "\r\n" + "\r\n" +
                        @"                             generate 子命令参数如下：" + "\r\n" +
                        @"                             <input file> 为每行包含一个 SMILES 编码的文本文件，" + "\r\n" +
                        @"                             <output file>  保存结果的输出文件	(必选)" + "\r\n" +
                        @"                             示例: MsfinderConsoleApp generate -i <input file> -o <output file>";

            ;

            Console.Error.WriteLine(error);

            return -1;
        }

        private static int argsAnnotatorError() {
            var error = @"MS-FINDER 命令行版碎片注释工具需要以下参数：" + "\r\n" +
                      @"          MsfinderConsoleApp annotate -i <input folder> -m <method file>" + "\r\n" +
                      @"                      其中: <input folder/input file> 为包含待处理 MAT/MSP 文件的文件夹，" + "\r\n" +
                      @"                             或为包含 MAT/MSP 文件文件夹路径列表的文件路径 (必选)" + "\r\n" +
                      @"                             <method file>	保存处理参数的方法文件	(必选)";
            Console.Error.WriteLine(error);

            return -1;
        }

        private static int argsGeneratorError() {
            var error = @"Fragment generator in Msfinder Console App requires the following args:" + "\r\n" +
                        @"          MsfinderConsoleApp.exe generate -i <input file> -o <output file>" + "\r\n" +
                        @"                      Where: <input file> is the file containing SMILES codes in each line," + "\r\n" +
                        @"                             <output file>  is the file to save results	(required)";
            Console.Error.WriteLine(error);

            return -1;
        }

    }
}
