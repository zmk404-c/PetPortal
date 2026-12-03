using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace PetPortal
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void zhaohuan_Click(object sender, RoutedEventArgs e)
        {
            // 创建 WinForms 桌宠窗口。
            var petForm = new son1();

            // 使用无 Owner 的 Show()，让桌宠成为独立的顶层窗口。
            // 如果调用 Show(owner)，桌宠会成为主窗口的从属窗口；Windows 会在主窗口
            // 最小化时自动最小化从属窗口，因此这里不能把 WPF 主窗口设为 Owner。
            petForm.Show();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 弹一个窗口询问是否退出
            var result = MessageBox.Show("确定要关闭吗？ 关闭后宠物也会关闭 推荐最小化此窗口", "提示", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.No)
            {
                e.Cancel = true; // 阻止关闭
            }
        }
    }
}
