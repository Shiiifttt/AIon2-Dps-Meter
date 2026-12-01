using AionDpsMeter.UI.ViewModels;
using System.Windows;
using System.Windows.Input;

namespace AionDpsMeter.UI
{
    /// <summary>Every player's DPS on one graph, live or for a saved fight.</summary>
    public partial class RaidGraphWindow : Window
    {
        public RaidGraphWindow()
        {
            InitializeComponent();
        }

        // Dragging only from the header, so the chart below stays free for hovering.
        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                DragMove();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosed(EventArgs e)
        {
            (DataContext as RaidGraphViewModel)?.Dispose();
            base.OnClosed(e);
        }
    }
}
