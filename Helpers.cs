using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace BoardingHouseFinder2
{
    static class Theme
    {
        public const string Title = "#C9B6E4";
        public const string Accent = "#A7C7E7";
        public const string Good = "#B5EAD7";
        public const string Bad = "#FFB7B2";
        public const string Warn = "#FFDAC1";
        public const string Muted = "#B8B5C9";
        public const string Border = "#8F8AA8";

        public static readonly Color AccentColor = new Color(0xA7, 0xC7, 0xE7);
        public static readonly Color GoodColor = new Color(0xB5, 0xEA, 0xD7);
        public static readonly Color BadColor = new Color(0xFF, 0xB7, 0xB2);
        public static readonly Color WarnColor = new Color(0xFF, 0xDA, 0xC1);
        public static readonly Color MutedColor = new Color(0xB8, 0xB5, 0xC9);
    }

    static class Ui
    {
        private static void HouseLine(string pad, string markup)
        {
            AnsiConsole.MarkupLine(pad + markup);
        }

        private static void DrawHouse()
        {
            const int width = 19;
            string pad = new string(' ', Math.Max(0, (ScreenWidth - width) / 2));
            string roof = "[" + Theme.Bad + "]";
            string wall = "[" + Theme.Title + "]";
            string glass = "[" + Theme.Accent + "]";
            string door = "[" + Theme.Warn + "]";
            string window = glass + "[[ ]][/]";
            string rooms = wall + " |[/] " + window + "  " + window + "  " + window + " " + wall + "|[/]";

            HouseLine(pad, roof + "  _______________[/]");
            HouseLine(pad, roof + " /               \\[/]");
            HouseLine(pad, roof + "/_________________\\[/]");
            HouseLine(pad, rooms);
            HouseLine(pad, rooms);
            HouseLine(pad, wall + " |______[/]" + door + "| |[/]" + wall + "______|[/]");
        }

        public static void Banner()
        {
            AnsiConsole.WriteLine();
            DrawHouse();
            AnsiConsole.WriteLine();
            AnsiConsole.Write(new Markup("[bold " + Theme.Title + "]BOARDING HOUSE FINDER AND MANAGEMENT SYSTEM[/]").Centered());
            AnsiConsole.WriteLine();
            AnsiConsole.Write(new Markup("[" + Theme.Muted + "]CEBU CITY[/]").Centered());
            AnsiConsole.WriteLine();
            Rule rule = new Rule();
            rule.Style = Style.Parse(Theme.Border);
            AnsiConsole.Write(rule);
        }

        public static void Title(string text)
        {
            AnsiConsole.WriteLine();
            Rule rule = new Rule("[bold " + Theme.Title + "]" + Markup.Escape(text) + "[/]");
            rule.Justification = Justify.Left;
            rule.Style = Style.Parse(Theme.Border);
            AnsiConsole.Write(rule);
        }

        public static Action? BeforeMenu;

        public static int Choose(string[] options)
        {
            if (BeforeMenu != null)
            {
                BeforeMenu();
            }
            InputHelper.CancelHintShown = false;
            return Select(null, options);
        }

        public static int Select(string? title, string[] options)
        {
            if (!InputHelper.Interactive)
            {
                if (title != null)
                {
                    AnsiConsole.MarkupLine("[bold " + Theme.Title + "]" + Markup.Escape(title) + "[/]");
                }
                for (int i = 0; i < options.Length; i++)
                {
                    AnsiConsole.MarkupLine("[" + Theme.Accent + "]" + (i + 1) + ".[/] " + Markup.Escape(options[i]));
                }
                return InputHelper.ReadChoice(1, options.Length);
            }

            SelectionPrompt<int> prompt = new SelectionPrompt<int>();
            if (title != null)
            {
                prompt.Title(Markup.Escape(title));
            }
            prompt.PageSize(15);
            prompt.WrapAround = true;
            prompt.HighlightStyle(new Style(Theme.AccentColor));
            prompt.MoreChoicesText("[" + Theme.Muted + "](move down to see more)[/]");
            prompt.UseConverter(delegate (int i) { return Markup.Escape(options[i - 1]); });
            for (int i = 1; i <= options.Length; i++)
            {
                prompt.AddChoice(i);
            }

            int picked = AnsiConsole.Prompt(prompt);

            string echo = "";
            if (title != null)
            {
                echo = Markup.Escape(title) + ": ";
            }
            AnsiConsole.MarkupLine("[" + Theme.Muted + "]" + echo + "[/]" + Markup.Escape(options[picked - 1]));
            return picked;
        }

        public static int SelectOrCancel(string title, string[] options)
        {
            string[] withCancel = new string[options.Length + 1];
            Array.Copy(options, withCancel, options.Length);
            withCancel[options.Length] = "Cancel";

            int picked = Select(title, withCancel);
            if (picked == withCancel.Length)
            {
                throw new InputCancelledException();
            }
            return picked;
        }

        public static T? Pick<T>(string title, ArrayList records, Func<T, string> label) where T : class
        {
            if (records.Count == 0)
            {
                Note("There is nothing to choose from.");
                return null;
            }

            string[] options = new string[records.Count + 1];
            for (int i = 0; i < records.Count; i++)
            {
                options[i] = label((T)records[i]!);
            }
            options[records.Count] = "Back";

            int c = Select(title, options);
            if (c == options.Length)
            {
                return null;
            }
            return (T)records[c - 1]!;
        }

        private static string Format(string message, object[] args)
        {
            if (args == null || args.Length == 0)
            {
                return message;
            }
            return string.Format(CultureInfo.InvariantCulture, message, args);
        }

        public static void Line(string message, params object[] args)
        {
            Console.WriteLine(Format(message, args));
        }

        public static void Success(string message, params object[] args)
        {
            AnsiConsole.MarkupLine("[" + Theme.Good + "]" + Markup.Escape(Format(message, args)) + "[/]");
        }

        public static void Error(string message, params object[] args)
        {
            AnsiConsole.MarkupLine("[" + Theme.Bad + "]" + Markup.Escape(Format(message, args)) + "[/]");
        }

        public static void Warn(string message, params object[] args)
        {
            AnsiConsole.MarkupLine("[" + Theme.Warn + "]" + Markup.Escape(Format(message, args)) + "[/]");
        }

        public static void Note(string message, params object[] args)
        {
            AnsiConsole.MarkupLine("[" + Theme.Muted + "]" + Markup.Escape(Format(message, args)) + "[/]");
        }

        public static string ColorFor(string value)
        {
            if (value == "Paid" || value == "Available" || value == "Approved" || value == "Fixed" ||
                value == "Active" || value == "Checked In" || value == "Yes")
            {
                return Theme.Good;
            }
            if (value == "Overdue" || value == "Rejected" || value == "Occupied" || value == "Fully Occupied" ||
                value == "Deactivated")
            {
                return Theme.Bad;
            }
            if (value == "Pending" || value == "Due Soon" || value == "Reserved" || value == "In Progress" ||
                value == "Unpaid" || value == "New")
            {
                return Theme.Warn;
            }
            if (value == "Under Maintenance" || value == "Cancelled" || value == "Checked Out" || value == "No" ||
                value == "Read")
            {
                return Theme.Muted;
            }
            return "";
        }

        private static bool IsNumberColumn(ArrayList rows, int column)
        {
            bool any = false;
            foreach (string[] row in rows)
            {
                if (column >= row.Length || row[column] == null || row[column].Trim() == "")
                {
                    continue;
                }

                string text = row[column].Trim();
                if (text.StartsWith("PHP "))
                {
                    text = text.Substring(4);
                }
                text = text.TrimEnd('%');

                if (text.Length > 1 && text[0] == '0' && char.IsDigit(text[1]))
                {
                    return false;
                }

                foreach (char c in text)
                {
                    if (!char.IsDigit(c) && c != ',' && c != '.' && c != '/')
                    {
                        return false;
                    }
                }
                any = true;
            }
            return any;
        }

        private static string Colored(string? value)
        {
            string text = value ?? "";
            string color = ColorFor(text);
            if (color == "")
            {
                return Markup.Escape(text);
            }
            return "[" + color + "]" + Markup.Escape(text) + "[/]";
        }

        public static int ScreenWidth
        {
            get
            {
                return AnsiConsole.Profile.Width;
            }
        }

        public static void ShowTable(string title, string[] headers, ArrayList rows)
        {
            ShowTable(title, headers, rows, true);
        }

        public static void ShowTable(string title, string[] headers, ArrayList rows, bool showCount)
        {
            ShowTable(title, headers, rows, showCount, null);
        }

        private static Table NewTable(string title)
        {
            Table table = new Table();
            table.Border(TableBorder.Rounded);
            table.BorderStyle(Style.Parse(Theme.Border));
            table.Title("[bold " + Theme.Title + "]" + Markup.Escape(title) + "[/]");
            table.Expand();
            return table;
        }

        private static int NaturalWidth(string[] headers, ArrayList rows)
        {
            int total = 1;
            for (int i = 0; i < headers.Length; i++)
            {
                int widest = headers[i].Length;
                foreach (string[] row in rows)
                {
                    if (i < row.Length && row[i] != null && row[i].Length > widest)
                    {
                        widest = row[i].Length;
                    }
                }
                total = total + widest + 3;
            }
            return total;
        }

        private static int[] Stretch(int[] widths)
        {
            int used = widths.Length + 1;
            foreach (int w in widths)
            {
                used = used + w + 2;
            }

            int spare = ScreenWidth - used;
            int[] result = (int[])widths.Clone();
            for (int i = 0; i < result.Length && spare > 0; i++)
            {
                int share = spare / (result.Length - i);
                result[i] = result[i] + share;
                spare = spare - share;
            }
            return result;
        }

        public static void ShowTable(string title, string[] headers, ArrayList rows, bool showCount, int[]? widths)
        {
            Table table = NewTable(title);

            if (widths == null && NaturalWidth(headers, rows) > ScreenWidth)
            {
                table.ShowRowSeparators();
            }

            AnsiConsole.WriteLine();

            if (widths != null)
            {
                widths = Stretch(widths);
            }

            for (int i = 0; i < headers.Length; i++)
            {
                TableColumn column = new TableColumn("[bold " + Theme.Accent + "]" + Markup.Escape(headers[i]) + "[/]");
                column.Padding(1, 0, 1, 0);
                bool roomLabel = headers[i] == "Room" || headers[i] == "Room No";
                if (!roomLabel && IsNumberColumn(rows, i))
                {
                    column.RightAligned();
                }
                if (widths != null && i < widths.Length)
                {
                    column.Width(widths[i]);
                    column.NoWrap();
                }
                table.AddColumn(column);
            }

            foreach (string[] row in rows)
            {
                IRenderable[] cells = new IRenderable[headers.Length];
                for (int i = 0; i < headers.Length; i++)
                {
                    string value = "";
                    if (i < row.Length)
                    {
                        value = row[i];
                    }
                    cells[i] = new Markup(Colored(value));
                }
                table.AddRow(cells);
            }

            AnsiConsole.Write(table);
            if (showCount)
            {
                Note("Total records: {0}", rows.Count);
            }
        }

        public static void ShowCard(string title, ArrayList pairs)
        {
            int labelWidth = 0;
            foreach (string[] pair in pairs)
            {
                labelWidth = Math.Max(labelWidth, pair[0].Length);
            }

            Table table = NewTable(title);
            table.HideHeaders();
            TableColumn labels = new TableColumn("");
            labels.Width(labelWidth);
            labels.NoWrap();
            table.AddColumn(labels);
            table.AddColumn(new TableColumn(""));

            AnsiConsole.WriteLine();

            foreach (string[] pair in pairs)
            {
                table.AddRow(new Markup("[" + Theme.Accent + "]" + Markup.Escape(pair[0]) + "[/]"), new Markup(Colored(pair[1])));
            }

            AnsiConsole.Write(table);
        }

        public static string[] Pair(string label, string value)
        {
            return new string[] { label, value };
        }

        private static int ChartWidth
        {
            get
            {
                return ScreenWidth;
            }
        }

        public static string ChartValue(double value, string unit)
        {
            if (unit == "PHP")
            {
                return TableFormatter.Money(value);
            }
            if (unit == "%")
            {
                return value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
            }
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static void ShowBarChart(string title, string[] labels, double[] values, string unit)
        {
            if (labels.Length == 0)
            {
                return;
            }

            BarChart chart = new BarChart();
            chart.Width(ChartWidth);
            if (unit == "%")
            {
                chart.WithMaxValue(100);
            }
            chart.UseValueFormatter(delegate (double v) { return ChartValue(v, unit); });
            for (int i = 0; i < labels.Length; i++)
            {
                chart.AddItem(Markup.Escape(labels[i]), values[i], Theme.AccentColor);
            }

            AnsiConsole.WriteLine();
            AnsiConsole.Write(new Markup("[bold " + Theme.Title + "]" + Markup.Escape(title) + "[/]").Centered());
            AnsiConsole.WriteLine();
            AnsiConsole.Write(chart);
        }

        public static void ShowBreakdown(string title, string[] labels, double[] values, Color[] colors)
        {
            double total = 0;
            foreach (double v in values)
            {
                total = total + v;
            }
            if (total == 0)
            {
                return;
            }

            BreakdownChart chart = new BreakdownChart();
            chart.Width(ChartWidth);
            chart.ShowTagValues();
            chart.UseValueFormatter(delegate (double v) { return ChartValue(v, ""); });
            for (int i = 0; i < labels.Length; i++)
            {
                if (values[i] > 0)
                {
                    string share = (values[i] * 100 / total).ToString("0", CultureInfo.InvariantCulture) + "%";
                    chart.AddItem(Markup.Escape(labels[i] + " (" + share + ")"), values[i], colors[i]);
                }
            }

            AnsiConsole.WriteLine();
            AnsiConsole.Write(new Markup("[bold " + Theme.Title + "]" + Markup.Escape(title) + "[/]").Centered());
            AnsiConsole.WriteLine();
            AnsiConsole.Write(chart);
        }
    }

    static class InputHelper
    {
        private const double MaxMoney = 1000000;

        public static readonly bool Interactive = !Console.IsInputRedirected && AnsiConsole.Profile.Capabilities.Interactive;

        public static bool CancelHintShown = false;

        private static string ReadLineOrEnd(string message)
        {
            if (Interactive)
            {
                if (!CancelHintShown)
                {
                    Ui.Note("(Press Esc to cancel)");
                    CancelHintShown = true;
                }
                bool secret = message.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0;
                return ReadKeys(message.TrimEnd() + " ", secret);
            }

            Console.Write(message);
            string? line = Console.ReadLine();
            if (line == null)
            {
                throw new InputEndedException();
            }
            return line;
        }

        private static string ReadKeys(string message, bool secret)
        {
            Console.Write(message);
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Escape)
                {
                    Console.WriteLine();
                    throw new InputCancelledException();
                }
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    return text.ToString();
                }
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (text.Length > 0)
                    {
                        text.Length = text.Length - 1;
                        Console.Write("\b \b");
                    }
                    continue;
                }
                if (!char.IsControl(key.KeyChar))
                {
                    text.Append(key.KeyChar);
                    Console.Write(secret ? '*' : key.KeyChar);
                }
            }
        }

        public static void ClearScreen()
        {
            try
            {
                if (Console.IsOutputRedirected || !AnsiConsole.Profile.Capabilities.Ansi)
                {
                    Console.Clear();
                    return;
                }

                Console.Write("\u001b[2J\u001b[H");
                Console.Out.Flush();
                System.Threading.Thread.Sleep(100);
                Console.Write("\u001b[3J\u001b[H");
                Console.Out.Flush();
                System.Threading.Thread.Sleep(50);
                Console.Write("\u001b[3J");
                Console.Out.Flush();
            }
            catch (Exception)
            {
                Console.WriteLine("\n------------------------------------------------------------");
                Console.WriteLine(" CLEAN SCREEN - anything above this line is what the last user saw ");
                Console.WriteLine("------------------------------------------------------------");
            }
        }

        public static int ReadInt(string message, int min, int max)
        {
            int number;
            while (true)
            {
                if (int.TryParse(ReadLineOrEnd(message).Trim(), out number) && number >= min && number <= max)
                {
                    return number;
                }
                Ui.Error("Enter a number between {0} and {1}.", min, max);
            }
        }

        public static int ReadChoice(int min, int max)
        {
            int choice = ReadInt("Enter choice: ", min, max);
            Console.WriteLine();
            return choice;
        }

        public static double ReadAmount(string message, bool allowZero)
        {
            double number;
            while (true)
            {
                string text = ReadLineOrEnd(message).Trim().Replace(",", "");
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                    && !double.IsNaN(number) && number <= MaxMoney && (number > 0 || (allowZero && number == 0)))
                {
                    return number;
                }

                if (allowZero)
                {
                    Ui.Error("Enter 0 or an amount not more than {0}.", TableFormatter.Money(MaxMoney));
                }
                else
                {
                    Ui.Error("Enter an amount greater than 0 and not more than {0}.", TableFormatter.Money(MaxMoney));
                }
            }
        }

        public static string ReadText(string message)
        {
            string text = "";
            while (text == "")
            {
                text = ReadLineOrEnd(message).Trim();
                if (text == "")
                {
                    Ui.Error("Input cannot be empty.");
                }
            }
            return text;
        }

        public static string ReadOptionalText(string message)
        {
            return ReadLineOrEnd(message).Trim();
        }

        public static bool ReadYesNo(string message)
        {
            if (Interactive)
            {
                string question = message.Replace("(y/n)", "").Trim().TrimEnd(':').Trim();
                ConfirmationPrompt confirm = new ConfirmationPrompt(Markup.Escape(question));
                confirm.DefaultValue = false;
                return AnsiConsole.Prompt(confirm);
            }

            while (true)
            {
                string answer = ReadText(message).ToLower();
                if (answer == "y" || answer == "yes")
                {
                    return true;
                }
                if (answer == "n" || answer == "no")
                {
                    return false;
                }
                Ui.Error("Please answer y or n.");
            }
        }

        public static string ReadDate(string message, bool todayOrLater)
        {
            while (true)
            {
                string text = ReadText(message);
                DateTime date;
                if (!DateText.TryRead(text, out date))
                {
                    Ui.Error("Use the format yyyy-MM-dd, for example {0}.", DateText.Today());
                    continue;
                }
                if (todayOrLater && date.Date < DateTime.Now.Date)
                {
                    Ui.Error("The date cannot be in the past.");
                    continue;
                }
                return date.ToString(DateText.Format, CultureInfo.InvariantCulture);
            }
        }

        public static string ChooseFrom(string label, string[] options)
        {
            return options[Ui.SelectOrCancel(label, options) - 1];
        }

        public static int ChooseMonth()
        {
            string[] months = new string[12];
            for (int m = 1; m <= 12; m++)
            {
                months[m - 1] = DateText.MonthName(m);
            }
            return Ui.SelectOrCancel("Month", months);
        }

        public static int ChooseYear()
        {
            return PickYear("Year", false);
        }

        public static int ChooseYearOrAll()
        {
            return PickYear("Year", true);
        }

        private static int PickYear(string label, bool allowAll)
        {
            int thisYear = DateTime.Now.Year;
            ArrayList options = new ArrayList();
            if (allowAll)
            {
                options.Add("All years");
            }
            for (int y = thisYear + 1; y >= thisYear - 5; y--)
            {
                options.Add(y.ToString(CultureInfo.InvariantCulture));
            }
            options.Add("Other year...");

            string picked = (string)options[Ui.SelectOrCancel(label, (string[])options.ToArray(typeof(string))) - 1]!;
            if (picked == "All years")
            {
                return 0;
            }
            if (picked == "Other year...")
            {
                return ReadInt("Year (2000-2100): ", 2000, 2100);
            }
            return int.Parse(picked, CultureInfo.InvariantCulture);
        }

        public static int ChooseRating()
        {
            return Ui.SelectOrCancel("Rating", new string[] { "1 - Very Bad", "2 - Bad", "3 - Okay", "4 - Good", "5 - Excellent" });
        }
    }

    static class TableFormatter
    {
        public static string Build(string title, string[] headers, ArrayList rows)
        {
            int columns = headers.Length;
            int[] width = new int[columns];

            for (int i = 0; i < columns; i++)
            {
                width[i] = headers[i].Length;
            }

            foreach (string[] row in rows)
            {
                for (int i = 0; i < columns; i++)
                {
                    int size = Text(row, i).Length;
                    if (size > width[i])
                    {
                        width[i] = size;
                    }
                }
            }

            string nl = Environment.NewLine;
            string line = Rule(width);
            string text = nl + title + nl + line + nl + Row(headers, width) + nl + line + nl;

            foreach (string[] row in rows)
            {
                text = text + Row(row, width) + nl;
            }

            text = text + line + nl + "Total records: " + rows.Count + nl;
            return text;
        }

        private static string Text(string[] row, int i)
        {
            if (i < row.Length && row[i] != null)
            {
                return row[i].Trim();
            }
            return "";
        }

        private static string Rule(int[] width)
        {
            string text = "+";
            for (int i = 0; i < width.Length; i++)
            {
                text = text + new string('-', width[i] + 2) + "+";
            }
            return text;
        }

        private static string Row(string[] cells, int[] width)
        {
            string text = "|";
            for (int i = 0; i < width.Length; i++)
            {
                string value = Text(cells, i);
                text = text + " " + value + new string(' ', width[i] - value.Length) + " |";
            }
            return text;
        }

        public static string BarChart(string title, string[] labels, double[] values, string unit)
        {
            string nl = Environment.NewLine;
            int labelWidth = 0;
            double max = 0;
            for (int i = 0; i < labels.Length; i++)
            {
                labelWidth = Math.Max(labelWidth, labels[i].Length);
                max = Math.Max(max, values[i]);
            }
            if (unit == "%")
            {
                max = 100;
            }

            const int barWidth = 40;
            string text = nl + title + nl;
            for (int i = 0; i < labels.Length; i++)
            {
                int length = 0;
                if (max > 0)
                {
                    length = (int)Math.Round(values[i] / max * barWidth);
                }
                text = text + labels[i].PadRight(labelWidth) + " | " + new string('#', length) + " " +
                       Ui.ChartValue(values[i], unit) + nl;
            }
            return text;
        }

        public static string Money(double amount)
        {
            return String.Format(CultureInfo.InvariantCulture, "PHP {0:N0}", amount);
        }

        public static string Num(int number)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        public static string Percent(int part, int whole)
        {
            if (whole == 0)
            {
                return "0.0%";
            }
            double rate = part * 100.0 / whole;
            return rate.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }
    }

    static class FileHandler
    {
        public static readonly string AppFolder = FindAppFolder();
        public static readonly string DataFolder = Path.Combine(AppFolder, "data");
        const char Separator = '|';

        private static string FindAppFolder()
        {
            DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (dir.GetFiles("*.csproj").Length > 0)
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            return AppContext.BaseDirectory;
        }

        public static string DataPath(string fileName)
        {
            return Path.Combine(DataFolder, fileName);
        }

        public static ArrayList LoadLines(string path)
        {
            ArrayList lines = new ArrayList();
            string[] all = File.ReadAllLines(path);

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Trim() != "")
                {
                    lines.Add(all[i]);
                }
            }

            return lines;
        }

        public static bool SaveLines(string path, ArrayList lines)
        {
            string temp = path + ".tmp";
            string[] all = (string[])lines.ToArray(typeof(string));

            try
            {
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                File.WriteAllLines(temp, all);

                if (File.Exists(path))
                {
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }

                return true;
            }
            catch (Exception error)
            {
                Ui.Error("Could not save {0}: {1}", path, error.Message);
                TryDelete(temp);
                return false;
            }
        }

        public static string Clean(string? text)
        {
            if (text == null)
            {
                return "";
            }
            return text.Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        public static string[]? Split(string line, int expectedFields)
        {
            string[] parts = line.Split(Separator);
            if (parts.Length != expectedFields)
            {
                return null;
            }
            return parts;
        }

        public static string Join(params object[] values)
        {
            string line = "";
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0)
                {
                    line = line + Separator;
                }
                line = line + ToText(values[i]);
            }
            return line;
        }

        private static string ToText(object value)
        {
            if (value == null)
            {
                return "";
            }
            if (value is Role)
            {
                return ((int)(Role)value).ToString(CultureInfo.InvariantCulture);
            }
            if (value is double)
            {
                return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            }
            if (value is int)
            {
                return ((int)value).ToString(CultureInfo.InvariantCulture);
            }
            if (value is bool)
            {
                if ((bool)value)
                {
                    return "1";
                }
                return "0";
            }
            return Clean(value.ToString());
        }

        public static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }
    }

    static class Field
    {
        public static int Int(string text)
        {
            return int.Parse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        public static double Money(string text)
        {
            double value = double.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
            if (value < 0 || double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new FormatException("Bad amount: " + text);
            }
            return value;
        }

        public static bool Flag(string text)
        {
            return text.Trim() == "1";
        }
    }

    static class DateText
    {
        public const string Format = "yyyy-MM-dd";

        public static string Today()
        {
            return DateTime.Now.ToString(Format, CultureInfo.InvariantCulture);
        }

        public static string NowText()
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        public static string DaysFromToday(int days)
        {
            return DateTime.Now.AddDays(days).ToString(Format, CultureInfo.InvariantCulture);
        }

        public static bool TryRead(string text, out DateTime date)
        {
            return DateTime.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        public static bool IsBeforeToday(string text)
        {
            DateTime date;
            return TryRead(text, out date) && date.Date < DateTime.Now.Date;
        }

        public static int DaysUntil(string text)
        {
            DateTime date;
            if (!TryRead(text, out date))
            {
                return int.MaxValue;
            }
            return (int)(date.Date - DateTime.Now.Date).TotalDays;
        }

        public static int DaysSince(string text)
        {
            DateTime date;
            if (!TryRead(text, out date))
            {
                return 0;
            }
            int days = (int)(DateTime.Now.Date - date.Date).TotalDays;
            if (days < 0)
            {
                return 0;
            }
            return days;
        }

        public static string MonthName(int month)
        {
            string[] names = new string[] { "January", "February", "March", "April", "May", "June",
                                            "July", "August", "September", "October", "November", "December" };
            if (month < 1 || month > 12)
            {
                return "Month " + month;
            }
            return names[month - 1];
        }
    }

    static class TextHelper
    {
        public static bool Has(string text, string keyword)
        {
            return text.ToLower().Contains(keyword.ToLower().Trim());
        }

        public static bool HasEvery(string stored, string wanted)
        {
            string[] need = Words(wanted);
            string[] have = Words(stored);

            if (need.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < need.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < have.Length; j++)
                {
                    if (have[j].Contains(need[i]))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return false;
                }
            }
            return true;
        }

        public static string[] Words(string text)
        {
            ArrayList parts = new ArrayList();
            string[] pieces = text.ToLower().Split(',');

            for (int i = 0; i < pieces.Length; i++)
            {
                string piece = pieces[i].Trim();
                if (piece != "")
                {
                    parts.Add(piece);
                }
            }

            return (string[])parts.ToArray(typeof(string));
        }
    }

    static class ReceiptPrinter
    {
        public static ArrayList Lines(Database db, Payment p)
        {
            Bill? b = db.Bills.FindById(p.BillId);
            BoardingHouse? h = db.Houses.FindById(p.HouseId);
            ArrayList lines = new ArrayList();

            lines.Add(Ui.Pair("Receipt No", p.ReceiptNumber));
            lines.Add(Ui.Pair("Date Paid", p.DatePaid));
            lines.Add(Ui.Pair("Paid By", db.NameOf(p.TenantId)));

            if (h != null)
            {
                lines.Add(Ui.Pair("Boarding House", h.Name + " (House " + h.Id + ")"));
                lines.Add(Ui.Pair("Location", h.Address + ", " + h.Barangay));
                lines.Add(Ui.Pair("Nearby School", h.NearbySchool));
                lines.Add(Ui.Pair("Owner", db.NameOf(h.OwnerId)));
            }
            else
            {
                lines.Add(Ui.Pair("House ID", TableFormatter.Num(p.HouseId)));
            }

            if (b != null)
            {
                lines.Add(Ui.Pair("Room", db.RoomLabel(b.RoomId)));
                lines.Add(Ui.Pair("Payment For", b.BillType + " (" + b.PeriodText + ")"));
                lines.Add(Ui.Pair("Bill Amount", TableFormatter.Money(b.Amount)));
            }

            lines.Add(Ui.Pair("Amount Paid", TableFormatter.Money(p.Amount)));
            lines.Add(Ui.Pair("Paid Through", p.Method));
            if (p.Reference != "")
            {
                lines.Add(Ui.Pair("Reference No", p.Reference));
            }
            if (b != null)
            {
                lines.Add(Ui.Pair("Remaining Balance", TableFormatter.Money(db.BillBalance(b))));
            }
            lines.Add(Ui.Pair("Received By", db.NameOf(p.RecordedById)));
            return lines;
        }

        public static void Show(Database db, Payment p)
        {
            Ui.ShowCard("Official Receipt", Lines(db, p));
            Ui.Note("Thank you. Keep this receipt as proof of payment.");
        }

        public static string PlainText(Database db, Payment p)
        {
            string nl = Environment.NewLine;
            string edge = new string('-', 52);
            string text = edge + nl + "                 OFFICIAL RECEIPT" + nl +
                          "   Student Boarding House Finder (Cebu City)" + nl + edge + nl;

            foreach (string[] pair in Lines(db, p))
            {
                text = text + pair[0].PadRight(18) + ": " + pair[1] + nl;
            }

            text = text + edge + nl + "   Thank you. Keep this receipt as proof of payment." + nl + edge + nl;
            return text;
        }

        public static string Save(Database db, Payment p)
        {
            string folder = "receipts";
            string path = Path.Combine(folder, p.ReceiptNumber + ".txt");

            try
            {
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }
                File.WriteAllText(path, PlainText(db, p));
                return path;
            }
            catch (Exception error)
            {
                Ui.Error("Could not save the receipt: {0}", error.Message);
                return "";
            }
        }
    }

    class ReportDoc
    {
        private string title;
        private string scope;
        private string generated;
        private ArrayList sections = new ArrayList();
        private ArrayList notes = new ArrayList();
        private ArrayList charts = new ArrayList();

        public ReportDoc(string title, string scope)
        {
            this.title = title;
            this.scope = scope;
            generated = DateText.NowText();
        }

        public string FileName
        {
            get
            {
                return title.ToLower().Replace(" ", "_");
            }
        }

        public void AddTable(string tableTitle, string[] headers, ArrayList rows)
        {
            sections.Add(new object[] { tableTitle, headers, rows });
        }

        public void AddNote(string text)
        {
            notes.Add(text);
        }

        public void AddChart(string chartTitle, string[] labels, double[] values, string unit)
        {
            if (labels.Length > 0)
            {
                charts.Add(new object[] { chartTitle, labels, values, unit });
            }
        }

        public void Show()
        {
            Ui.Title(title);
            Ui.Note("Scope: {0}", scope);
            Ui.Note("Generated: {0}", generated);

            foreach (object[] section in sections)
            {
                Ui.ShowTable((string)section[0], (string[])section[1], (ArrayList)section[2]);
            }
            foreach (object[] chart in charts)
            {
                Ui.ShowBarChart((string)chart[0], (string[])chart[1], (double[])chart[2], (string)chart[3]);
            }
            AnsiConsole.WriteLine();
            foreach (string note in notes)
            {
                Ui.Line(note);
            }
        }

        public string ToPlainText()
        {
            string nl = Environment.NewLine;
            string text = "==================== " + title + " ====================" + nl +
                          "Scope: " + scope + nl + "Generated: " + generated + nl;

            foreach (object[] section in sections)
            {
                text = text + TableFormatter.Build((string)section[0], (string[])section[1], (ArrayList)section[2]);
            }
            foreach (object[] chart in charts)
            {
                text = text + TableFormatter.BarChart((string)chart[0], (string[])chart[1], (double[])chart[2], (string)chart[3]);
            }
            text = text + nl;
            foreach (string note in notes)
            {
                text = text + note + nl;
            }
            return text;
        }

        public void OfferToSave()
        {
            if (!InputHelper.ReadYesNo("Save this report as a printable file? (y/n): "))
            {
                return;
            }

            try
            {
                string folder = "reports";
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                string path = Path.Combine(folder, FileName + "_" +
                              DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".txt");
                File.WriteAllText(path, ToPlainText());
                Ui.Success("Saved to {0}", path);
            }
            catch (Exception error)
            {
                Ui.Error("Could not save the file: {0}", error.Message);
            }
        }
    }
}
