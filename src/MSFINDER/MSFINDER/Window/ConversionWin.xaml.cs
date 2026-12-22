using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Rfx.Riken.OsakaUniv
{
    /// <summary>
    /// Interaction logic for ConversionWin.xaml
    /// </summary>
    public partial class ConversionWin : Window
    {
        private string targetFormat;

        public ConversionWin(string targetFormat) {
            InitializeComponent();
            this.targetFormat = targetFormat;
        }

        private void Click_Cancel(object sender, RoutedEventArgs e) {
            this.Close();
        }

        private void Convert_Click(object sender, RoutedEventArgs e) {
            var filepath = this.TextBox_FilePath.Text;
            var folderpath = this.TextBox_FolderPath.Text;

            if (filepath == null || filepath == string.Empty || folderpath == null || folderpath == string.Empty) {
                MessageBox.Show("请设置文件路径和导出文件夹", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (!System.IO.File.Exists(filepath)) {
                MessageBox.Show("所选路径下不存在文件", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (!System.IO.Directory.Exists(folderpath)) {
                MessageBox.Show("所选路径下不存在文件夹", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (this.targetFormat == "mgf") {
                MgfParser.ConvertMgfToSeparatedMSPs(filepath, folderpath);
            }
            else {
                MspFileParcer.ConvertMspToSeparatedMSPs(filepath, folderpath);
            }

            this.Close();
        }

        private void Click_BrowseFilePath(object sender, RoutedEventArgs e) {

            var ofd = new OpenFileDialog();
            if (this.targetFormat == "mgf") {
                ofd.Filter = "MGF 文件 (*.mgf)|*.mgf";
                ofd.Title = "导入 MGF 文件";
            }
            else {
                ofd.Filter = "MSP 谱库文件 (*.msp)|*.msp";
                ofd.Title = "导入 MSP 文件";
            }

            ofd.RestoreDirectory = true;

            if (ofd.ShowDialog() == true) {
                this.TextBox_FilePath.Text = ofd.FileName;
            }
        }

        private void Click_BrowseFolderPath(object sender, RoutedEventArgs e) {
            var fbd = new System.Windows.Forms.FolderBrowserDialog();
            fbd.RootFolder = Environment.SpecialFolder.Desktop;
            fbd.Description = "选择导出文件夹。";
            fbd.SelectedPath = System.Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

            if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK) {
                this.TextBox_FolderPath.Text = fbd.SelectedPath;
            }
        }
    }
}
