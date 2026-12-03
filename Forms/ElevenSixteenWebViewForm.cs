using Microsoft.Web.WebView2.WinForms;

namespace TherapieTerminPlaner
{
    public class ElevenSixteenWebViewForm : Form
    {
        public WebView2 Browser { get; }

        public ElevenSixteenWebViewForm()
        {
            Text = "116117-Webansicht";
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(860, 620);
            Size = MinimumSize;

            Browser = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.White
            };

            Controls.Add(Browser);
        }
    }
}
