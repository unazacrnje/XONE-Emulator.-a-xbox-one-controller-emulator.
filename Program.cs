using System;
using System.Linq;
using System.Threading;
using HidSharp;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using Spectre.Console;

class Program
{
    static void Main(string[] args)
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("XONE").Centered().Color(Color.Cyan1));
        AnsiConsole.Write(new Rule("[yellow]v1.0.0[/]").Centered());
        AnsiConsole.WriteLine();

        var statusTable = new Table().Border(TableBorder.Rounded).Expand();
        statusTable.AddColumn(new TableColumn("[blue]Component[/]").Centered());
        statusTable.AddColumn(new TableColumn("[blue]Status[/]").Centered());

        bool driverOk = false;
        ViGEmClient? client = null;
        try
        {
            client = new ViGEmClient();
            driverOk = true;
            statusTable.AddRow("ViGEmBus Driver", "[green]FOUND[/]");
        }
        catch
        {
            statusTable.AddRow("ViGEmBus Driver", "[red]MISSING[/]");
        }

        var loader = DeviceList.Local;
        var ds4 = loader.GetHidDevices(0x054C).FirstOrDefault(d => d.ProductID == 0x05C4 || d.ProductID == 0x09CC);
        
        if (ds4 != null)
            statusTable.AddRow("DS4 Controller", "[green]CONNECTED[/]");
        else
            statusTable.AddRow("DS4 Controller", "[red]NOT FOUND[/]");

        AnsiConsole.Write(statusTable);
        AnsiConsole.WriteLine();

        if (!driverOk)
        {
            AnsiConsole.MarkupLine("[bold red]CRITICAL:[/] ViGEmBus driver is required. Please install it to continue.");
            AnsiConsole.MarkupLine("[grey]Download: https://github.com/nefarius/ViGEmBus/releases[/]");
            return;
        }

        if (ds4 == null)
        {
            AnsiConsole.MarkupLine("[bold yellow]WAITING:[/] Connect your DS4 controller via USB or Bluetooth...");
            while (ds4 == null)
            {
                Thread.Sleep(1000);
                ds4 = loader.GetHidDevices(0x054C).FirstOrDefault(d => d.ProductID == 0x05C4 || d.ProductID == 0x09CC);
            }
            AnsiConsole.MarkupLine("[bold green]LINKED:[/] DS4 Controller detected!");
        }

        if (!ds4.TryOpen(out HidStream stream))
        {
            AnsiConsole.MarkupLine("[red]ERROR:[/] Access denied. Close other apps using the controller.");
            return;
        }

        var xbox = client!.CreateXbox360Controller();
        xbox.Connect();

        AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .Start("[bold blue]Emulation Active...[/]", ctx => {
                AnsiConsole.MarkupLine("[grey]Press Ctrl+C to terminate.[/]");
                
                byte[] buffer = new byte[64];
                while (true)
                {
                    try
                    {
                        int bytesRead = stream.Read(buffer);
                        if (bytesRead > 0 && buffer[0] == 0x01)
                        {
                            xbox.SetAxisValue(Xbox360Axis.LeftThumbX, (short)((buffer[1] - 128) * 256));
                            xbox.SetAxisValue(Xbox360Axis.LeftThumbY, (short)((127 - buffer[2]) * 256));
                            xbox.SetAxisValue(Xbox360Axis.RightThumbX, (short)((buffer[3] - 128) * 256));
                            xbox.SetAxisValue(Xbox360Axis.RightThumbY, (short)((127 - buffer[4]) * 256));
                            xbox.SetSliderValue(Xbox360Slider.LeftTrigger, buffer[8]);
                            xbox.SetSliderValue(Xbox360Slider.RightTrigger, buffer[9]);

                            byte b5 = buffer[5];
                            xbox.SetButtonState(Xbox360Button.X, (b5 & 0x10) != 0);
                            xbox.SetButtonState(Xbox360Button.A, (b5 & 0x20) != 0);
                            xbox.SetButtonState(Xbox360Button.B, (b5 & 0x40) != 0);
                            xbox.SetButtonState(Xbox360Button.Y, (b5 & 0x80) != 0);

                            byte b6 = buffer[6];
                            xbox.SetButtonState(Xbox360Button.LeftShoulder, (b6 & 0x01) != 0);
                            xbox.SetButtonState(Xbox360Button.RightShoulder, (b6 & 0x02) != 0);
                            xbox.SetButtonState(Xbox360Button.Back, (b6 & 0x10) != 0);
                            xbox.SetButtonState(Xbox360Button.Start, (b6 & 0x20) != 0);
                            xbox.SetButtonState(Xbox360Button.LeftThumb, (b6 & 0x40) != 0);
                            xbox.SetButtonState(Xbox360Button.RightThumb, (b6 & 0x80) != 0);

                            byte b7 = buffer[7];
                            xbox.SetButtonState(Xbox360Button.Guide, (b7 & 0x01) != 0);

                            int d = b5 & 0x0F;
                            xbox.SetButtonState(Xbox360Button.Up, d == 0 || d == 1 || d == 7);
                            xbox.SetButtonState(Xbox360Button.Right, d == 1 || d == 2 || d == 3);
                            xbox.SetButtonState(Xbox360Button.Down, d == 3 || d == 4 || d == 5);
                            xbox.SetButtonState(Xbox360Button.Left, d == 5 || d == 6 || d == 7);

                            xbox.SubmitReport();
                        }
                    }
                    catch { break; }
                }
            });

        xbox.Disconnect();
    }
}
