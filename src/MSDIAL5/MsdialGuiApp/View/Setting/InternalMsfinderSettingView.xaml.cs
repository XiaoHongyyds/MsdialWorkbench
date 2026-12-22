using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace CompMs.App.Msdial.View.Setting
{
    /// <summary>
    /// InternalMsfinderSettingView.xaml の相互作用ロジック
    /// </summary>
    public partial class InternalMsfinderSettingView : UserControl
    {
        public InternalMsfinderSettingView()
        {
            InitializeComponent();
        }

        private void Button_RtInChiKeyDictionaryFilepath_Browse_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "导入自定义 RT 与 InChIKey 词典",
                Filter = "文本文件 (*.txt)|*.txt;",
                RestoreDirectory = true,
                Multiselect = false,
            };

            if (ofd.ShowDialog() == true)
            {
                TextBox_RtInChIKeyDictionaryFilepath.Text = ofd.FileName;
            }
        }

        private void Button_RtSmilesDictionaryFilepath_Browse_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "导入自定义 RT 与 SMILES 词典",
                Filter = "文本文件 (*.txt)|*.txt",
                RestoreDirectory = true,
                Multiselect = false,
            };

            if (ofd.ShowDialog() == true)
            {
                TextBox_RtSmilesDictionaryFilepath.Text = ofd.FileName;
            }
        }

        private void Button_CcsAdductInChiKeyDictionaryFilepath_Browse_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "导入自定义 CCS、加合离子与 InChIKey 词典",
                Filter = "文本文件 (*.txt)|*.txt",
                RestoreDirectory = true,
                Multiselect = false,
            };

            if (ofd.ShowDialog() == true)
            {
                TextBox_CcsAdductInChIKeyDictionaryFilepath.Text = ofd.FileName;
            }
        }
    }
}
