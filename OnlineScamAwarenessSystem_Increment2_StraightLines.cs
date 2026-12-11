using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace OnlineScamAwarenessSystem
{
    // Handles text colors for the whole program.
    // UseAnsi = true  -> ANSI color codes (works in most online/web terminals).
    // UseAnsi = false -> standard Console colors (works in Visual Studio).
    public static class ConsoleStyle
    {
        public static bool UseAnsi = true;

        public static void Set(ConsoleColor color)
        {
            if (UseAnsi)
                Console.Write("\u001b[" + AnsiCode(color) + "m");
            else
                Console.ForegroundColor = color;
        }

        public static void Reset()
        {
            if (UseAnsi)
                Console.Write("\u001b[0m");
            else
                Console.ResetColor();
        }

        private static string AnsiCode(ConsoleColor color)
        {
            switch (color)
            {
                case ConsoleColor.Red: return "91";
                case ConsoleColor.Green: return "92";
                case ConsoleColor.Yellow: return "93";
                case ConsoleColor.Cyan: return "96";
                case ConsoleColor.DarkGray: return "90";
                case ConsoleColor.White: return "97";
                default: return "39";
            }
        }
    }

    // Draws every program table in the same clean Visual Studio-style layout.
    // The table has straight outer corners, vertical column dividers, one header
    // separator, and no horizontal lines between individual data rows.
    // Column widths shrink when needed to keep the full table inside the terminal.
    public static class ConsoleTable
    {
        public static void Print(string[] headers, int[] widths, List<string[]> rows,
            ConsoleColor?[] rowColors)
        {
            int[] actualWidths = new int[headers.Length];
            for (int c = 0; c < headers.Length; c++)
            {
                int width = c < widths.Length && widths[c] > 0
                    ? widths[c] : headers[c].Length;
                actualWidths[c] = Math.Max(width, headers[c].Length);
            }

            // Keep the complete table inside the terminal so long rows do not
            // wrap at the screen edge and break the vertical column borders.
            FitToTerminalWidth(actualWidths, headers);

            Console.WriteLine(MakeBorder(actualWidths, '┌', '┬', '┐'));
            PrintRow(headers, actualWidths, null);
            Console.WriteLine(MakeBorder(actualWidths, '├', '┼', '┤'));

            for (int r = 0; r < rows.Count; r++)
            {
                ConsoleColor? color = rowColors != null && r < rowColors.Length
                    ? rowColors[r] : null;
                PrintWrappedRow(rows[r], actualWidths, color);

                // A straight line between rows keeps every table easy to read.
                if (r < rows.Count - 1)
                    Console.WriteLine(MakeBorder(actualWidths, '├', '┼', '┤'));
            }

            Console.WriteLine(MakeBorder(actualWidths, '└', '┴', '┘'));
        }


        private static void FitToTerminalWidth(int[] widths, string[] headers)
        {
            int terminalWidth = 100;
            try
            {
                if (Console.WindowWidth > 0)
                    terminalWidth = Console.WindowWidth;
            }
            catch
            {
                // Some online coding terminals do not expose WindowWidth.
            }
            // CodeChum may report a wider virtual console than the visible pane.
            terminalWidth = Math.Min(terminalWidth, 100);

            // One left border, one right border per column, and cell padding.
            int maxContentWidth = terminalWidth - (3 * widths.Length + 3);
            int minimumContentWidth = 6 * widths.Length;
            if (maxContentWidth < minimumContentWidth)
                maxContentWidth = minimumContentWidth;

            int currentTotal = 0;
            foreach (int width in widths) currentTotal += width;
            if (currentTotal <= maxContentWidth) return;

            int remaining = maxContentWidth;
            for (int i = 0; i < widths.Length; i++)
            {
                int newWidth = (int)Math.Floor(
                    (double)widths[i] * maxContentWidth / currentTotal);
                newWidth = Math.Max(6, newWidth);
                widths[i] = newWidth;
                remaining -= newWidth;
            }

            // Give any leftover columns to the widest original columns first.
            while (remaining > 0)
            {
                int best = 0;
                for (int i = 1; i < widths.Length; i++)
                    if (widths[i] < widths[best]) best = i;
                widths[best]++;
                remaining--;
            }

            // Never make a column narrower than its heading.
            // Shorten the heading only when the terminal itself is unusually narrow.
            for (int i = 0; i < widths.Length; i++)
                if (widths[i] < headers[i].Length && maxContentWidth >= headers[i].Length + 6 * (widths.Length - 1))
                    widths[i] = headers[i].Length;
        }

        private static string MakeBorder(int[] widths, char left, char join, char right)
        {
            StringBuilder line = new StringBuilder();
            line.Append(left);
            for (int c = 0; c < widths.Length; c++)
            {
                line.Append(new string('─', widths[c] + 2));
                line.Append(c == widths.Length - 1 ? right : join);
            }
            return line.ToString();
        }

        private static void PrintRow(string[] values, int[] widths, ConsoleColor? color)
        {
            PrintWrappedRow(values, widths, color);
        }

        // Wraps long cell values instead of cutting them off with ellipses.
        // Every physical line keeps the vertical column borders aligned.
        private static void PrintWrappedRow(string[] values, int[] widths, ConsoleColor? color)
        {
            List<List<string>> cells = new List<List<string>>();
            int rowHeight = 1;

            for (int c = 0; c < widths.Length; c++)
            {
                string value = c < values.Length ? (values[c] ?? "") : "";
                List<string> lines = WrapText(value, widths[c]);
                cells.Add(lines);
                if (lines.Count > rowHeight) rowHeight = lines.Count;
            }

            if (color.HasValue) ConsoleStyle.Set(color.Value);
            for (int line = 0; line < rowHeight; line++)
            {
                Console.Write('│');
                for (int c = 0; c < widths.Length; c++)
                {
                    string value = line < cells[c].Count ? cells[c][line] : "";
                    Console.Write(" " + value.PadRight(widths[c]) + " │");
                }
                Console.WriteLine();
            }
            if (color.HasValue) ConsoleStyle.Reset();
        }

        private static List<string> WrapText(string value, int width)
        {
            List<string> lines = new List<string>();
            string[] paragraphs = (value ?? "").Replace("\r", "").Split('\n');

            foreach (string paragraph in paragraphs)
            {
                string[] words = paragraph.Split(new char[] { ' ', '\t' },
                    StringSplitOptions.RemoveEmptyEntries);
                string current = "";

                if (words.Length == 0)
                {
                    lines.Add("");
                    continue;
                }

                foreach (string originalWord in words)
                {
                    string word = originalWord;
                    while (word.Length > width)
                    {
                        if (current.Length > 0)
                        {
                            lines.Add(current);
                            current = "";
                        }
                        lines.Add(word.Substring(0, width));
                        word = word.Substring(width);
                    }

                    if (current.Length == 0)
                        current = word;
                    else if (current.Length + 1 + word.Length <= width)
                        current += " " + word;
                    else
                    {
                        lines.Add(current);
                        current = word;
                    }
                }

                if (current.Length > 0) lines.Add(current);
            }

            if (lines.Count == 0) lines.Add("");
            return lines;
        }
    }

    // Base class for the two account roles.
    // INCREMENT 2: passwords are now stored as SHA-256 hashes so that the
    // data files never contain readable passwords.
    public class UserAccount
    {
        public string Username { get; private set; }
        public string Role { get; private set; }
        public string PasswordHash { get; private set; }

        // Creates a new account from a plain-text password.
        public UserAccount(string username, string password, string role)
            : this(username, HashPassword(password), role, true)
        {
        }

        // Used when the password is already hashed (for example, loaded from a file).
        protected UserAccount(string username, string passwordHash, string role, bool isHash)
        {
            Username = username;
            PasswordHash = passwordHash;
            Role = role;
        }

        public static string HashPassword(string password)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password ?? ""));
                return BitConverter.ToString(bytes).Replace("-", "");
            }
        }

        public bool CheckPassword(string enteredPassword)
        {
            return PasswordHash == HashPassword(enteredPassword);
        }
    }

    // INCREMENT 2 (revised): a teacher belongs to one grade level (Teacher 1 up to Teacher 6).
    public class TeacherAccount : UserAccount
    {
        public int GradeLevel { get; private set; }

        public TeacherAccount(string username, string password, int gradeLevel)
            : base(username, password, "Teacher")
        {
            GradeLevel = gradeLevel;
        }

        private TeacherAccount(string username, string passwordHash, int gradeLevel, bool isHash)
            : base(username, passwordHash, "Teacher", true)
        {
            GradeLevel = gradeLevel;
        }

        // Rebuilds a teacher account from a saved record.
        public static TeacherAccount FromSavedData(string username, string passwordHash, int gradeLevel)
        {
            return new TeacherAccount(username, passwordHash, gradeLevel, true);
        }
    }

    public class StudentAccount : UserAccount
    {
        public int GradeLevel { get; private set; }

        // The student ID number (for example 25-0946-159) is saved as a hash, like the password.
        public string IdNumberHash { get; private set; }

        public StudentAccount(string username, string password, string idNumber, int gradeLevel)
            : base(username, password, "Student")
        {
            GradeLevel = gradeLevel;
            IdNumberHash = HashPassword(idNumber);
        }

        private StudentAccount(string username, string passwordHash, string idNumberHash,
            int gradeLevel, bool isHash)
            : base(username, passwordHash, "Student", true)
        {
            GradeLevel = gradeLevel;
            IdNumberHash = idNumberHash;
        }

        // INCREMENT 2: rebuilds a student account from a saved record.
        public static StudentAccount FromSavedData(string username, string passwordHash,
            int gradeLevel, string idNumberHash)
        {
            return new StudentAccount(username, passwordHash, idNumberHash, gradeLevel, true);
        }

        public bool CheckIdNumber(string enteredId)
        {
            return !string.IsNullOrEmpty(IdNumberHash) && IdNumberHash == HashPassword(enteredId);
        }
    }

    // Educational lesson assigned to a grade level and topic.
    public class LearningModule
    {
        public int GradeLevel { get; private set; }
        public string Category { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public string SafetyAction { get; private set; }

        public LearningModule(int gradeLevel, string category, string title,
            string description, string safetyAction)
        {
            GradeLevel = gradeLevel;
            Category = category;
            Title = title;
            Description = description;
            SafetyAction = safetyAction;
        }

        public void Display()
        {
            ConsoleStyle.Set(ConsoleColor.Cyan);
            Console.WriteLine("Topic: " + Category);
            ConsoleStyle.Reset();
            Console.WriteLine("Lesson: " + Title);
            Console.WriteLine("Explanation: " + Description);
            ConsoleStyle.Set(ConsoleColor.Green);
            Console.WriteLine("What to do: " + SafetyAction);
            ConsoleStyle.Set(ConsoleColor.DarkGray);
            Console.WriteLine(new string('─', 47));
            ConsoleStyle.Reset();
        }
    }

    // Prepared, fictional examples help students recognize online threats.
    public class ThreatExample
    {
        public string Category { get; private set; }
        public string Example { get; private set; }
        public string WarningSign { get; private set; }
        public string SafeResponse { get; private set; }

        public ThreatExample(string category, string example,
            string warningSign, string safeResponse)
        {
            Category = category;
            Example = example;
            WarningSign = warningSign;
            SafeResponse = safeResponse;
        }

        public void Display()
        {
            ConsoleStyle.Set(ConsoleColor.Cyan);
            Console.WriteLine("Threat: " + Category);
            ConsoleStyle.Set(ConsoleColor.Yellow);
            Console.WriteLine("Example: " + Example);
            ConsoleStyle.Set(ConsoleColor.Red);
            Console.WriteLine("Warning sign: " + WarningSign);
            ConsoleStyle.Set(ConsoleColor.Green);
            Console.WriteLine("Safe response: " + SafeResponse);
            ConsoleStyle.Set(ConsoleColor.DarkGray);
            Console.WriteLine(new string('─', 47));
            ConsoleStyle.Reset();
        }
    }

    public class CyberSafetyQuestion
    {
        // INCREMENT 2 (revised): every question has one of three difficulty levels.
        public static readonly string[] Levels = new string[] { "Easy", "Average", "Difficult" };

        public int GradeLevel { get; private set; }
        public string Difficulty { get; private set; }
        public string Category { get; private set; }
        public string Question { get; private set; }
        public string ChoiceA { get; private set; }
        public string ChoiceB { get; private set; }
        public string ChoiceC { get; private set; }
        private char correctAnswer;

        public char CorrectAnswer
        {
            get { return correctAnswer; }
        }

        public CyberSafetyQuestion(int gradeLevel, string difficulty, string category,
            string question, string choiceA, string choiceB, string choiceC, char correctAnswer)
        {
            GradeLevel = gradeLevel;
            Difficulty = difficulty;
            Category = category;
            Question = question;
            ChoiceA = choiceA;
            ChoiceB = choiceB;
            ChoiceC = choiceC;
            this.correctAnswer = char.ToUpper(correctAnswer);
        }

        public void SetDifficulty(string difficulty)
        {
            Difficulty = difficulty;
        }

        // Returns the matching level name, or null if the text is not a valid level.
        public static string NormalizeLevel(string text)
        {
            foreach (string level in Levels)
                if (level.Equals((text ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                    return level;
            return null;
        }

        public void Display(int number)
        {
            Console.WriteLine(number + ". [" + Category + "] " + Question);
            Console.WriteLine("   A. " + ChoiceA);
            Console.WriteLine("   B. " + ChoiceB);
            Console.WriteLine("   C. " + ChoiceC);
        }

        public bool IsCorrect(char answer)
        {
            return char.ToUpper(answer) == correctAnswer;
        }
    }

    // One saved quiz attempt of a student.
    public class QuizResult
    {
        public string Username { get; private set; }
        public int GradeLevel { get; private set; }
        public string Difficulty { get; private set; }
        public int Score { get; private set; }
        public int Total { get; private set; }
        public DateTime DateTaken { get; private set; }

        public QuizResult(string username, int gradeLevel, string difficulty, int score,
            int total, DateTime dateTaken)
        {
            Username = username;
            GradeLevel = gradeLevel;
            Difficulty = difficulty;
            Score = score;
            Total = total;
            DateTaken = dateTaken;
        }

        public double Percentage
        {
            get { return Total == 0 ? 0 : Score * 100.0 / Total; }
        }
    }

    // INCREMENT 2 (revised): a class created by a teacher.
    // Students of the same grade can enter it. Students of other grades can enter
    // only after the teacher enrolls them.
    public class ClassRoom
    {
        public string Name { get; private set; }
        public string TeacherUsername { get; private set; }
        public int GradeLevel { get; private set; }
        public List<string> EnrolledStudents { get; private set; }

        public ClassRoom(string name, string teacherUsername, int gradeLevel)
        {
            Name = name;
            TeacherUsername = teacherUsername;
            GradeLevel = gradeLevel;
            EnrolledStudents = new List<string>();
        }

        public bool IsEnrolled(string username)
        {
            foreach (string s in EnrolledStudents)
                if (s.Equals(username, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void Enroll(string username)
        {
            if (!IsEnrolled(username)) EnrolledStudents.Add(username);
        }

        // UPDATE: changes the name of the class.
        public void Rename(string newName)
        {
            Name = newName;
        }

        // Removes a student from the enrolled list. Returns false if the student was not enrolled.
        public bool Unenroll(string username)
        {
            for (int i = 0; i < EnrolledStudents.Count; i++)
            {
                if (EnrolledStudents[i].Equals(username, StringComparison.OrdinalIgnoreCase))
                {
                    EnrolledStudents.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        // Allowed only when the student is in the same grade as the class AND the teacher enrolled the student.
        public bool CanEnter(StudentAccount student)
        {
            return student.GradeLevel == GradeLevel && IsEnrolled(student.Username);
        }
    }

    // Average-score calculations used by the bar chart and the report file.
    public static class ResultStats
    {
        public static double AverageForGrade(List<QuizResult> results, int grade, out int count)
        {
            double sum = 0;
            count = 0;
            foreach (QuizResult r in results)
                if (r.GradeLevel == grade) { sum += r.Percentage; count++; }
            return count == 0 ? 0 : sum / count;
        }

        public static double AverageForYear(List<QuizResult> results, int year, out int count)
        {
            double sum = 0;
            count = 0;
            foreach (QuizResult r in results)
                if (r.DateTaken.Year == year) { sum += r.Percentage; count++; }
            return count == 0 ? 0 : sum / count;
        }

        public static double AverageForLevel(List<QuizResult> results, string level, out int count)
        {
            double sum = 0;
            count = 0;
            foreach (QuizResult r in results)
                if (r.Difficulty.Equals(level, StringComparison.OrdinalIgnoreCase))
                { sum += r.Percentage; count++; }
            return count == 0 ? 0 : sum / count;
        }

        // The newest year found in the saved results (the chart shows that year and the 2 before it).
        public static int LatestYear(List<QuizResult> results)
        {
            int latest = DateTime.Now.Year;
            if (results.Count > 0)
            {
                latest = results[0].DateTaken.Year;
                foreach (QuizResult r in results)
                    if (r.DateTaken.Year > latest) latest = r.DateTaken.Year;
            }
            return latest;
        }
    }

    // Draws a readable horizontal bar chart with a 0-100 percentage scale.
    // No external package is required.
    public static class ConsoleChart
    {
        // A line of 41 characters with a tick mark every 10 characters (0%, 25%, 50%, 75%, 100%).
        private static string Ruler(char tick)
        {
            StringBuilder line = new StringBuilder();
            for (int i = 0; i <= 40; i++)
                line.Append(i % 10 == 0 ? tick : '─');
            return line.ToString();
        }

        public static void DrawBars(string[] labels, double[] values, string[] notes)
        {
            const int chartWidth = 40;
            string labelSpace = new string(' ', 25);
            string axisSpace = new string(' ', 23);

            Console.WriteLine();
            Console.WriteLine("QUIZ RESULTS BAR CHART");
            Console.WriteLine("Each block represents about 2.5 percentage points.");
            Console.WriteLine(labelSpace + "0%".PadRight(10) + "25%".PadRight(10) +
                "50%".PadRight(10) + "75%".PadRight(10) + "100%");
            Console.WriteLine(axisSpace + "┌─" + Ruler('┬'));

            for (int i = 0; i < labels.Length; i++)
            {
                double value = Math.Max(0, Math.Min(100, values[i]));
                int barLength = (int)Math.Round(value / 100.0 * chartWidth);
                ConsoleColor color = value >= 75 ? ConsoleColor.Green
                    : (value >= 50 ? ConsoleColor.Yellow : ConsoleColor.Red);

                Console.Write((labels[i] + " (" + notes[i] + ")").PadRight(22));
                Console.Write(" │ ");
                ConsoleStyle.Set(color);
                Console.Write(new string('█', barLength));
                ConsoleStyle.Reset();
                Console.WriteLine(" " + value.ToString("F1") + "%");
            }
            Console.WriteLine(axisSpace + "└─" + Ruler('┴'));
        }
    }

    // Handles all reading and writing of text files.
    // Files are stored in a "Data" folder next to the program:
    //   students.txt, teachers.txt, classes.txt, modules.txt, questions.txt,
    //   quiz_results.txt, quiz_report.txt
    public class FileManager
    {
        private const char Separator = '|';
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

        private string folder;
        private string studentsPath;
        private string teachersPath;
        private string classesPath;
        private string modulesPath;
        private string questionsPath;
        private string resultsPath;

        // Problems found while loading (missing data, damaged lines, read errors).
        public List<string> Warnings { get; private set; }

        public FileManager()
        {
            folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
            studentsPath = Path.Combine(folder, "students.txt");
            teachersPath = Path.Combine(folder, "teachers.txt");
            classesPath = Path.Combine(folder, "classes.txt");
            modulesPath = Path.Combine(folder, "modules.txt");
            questionsPath = Path.Combine(folder, "questions.txt");
            resultsPath = Path.Combine(folder, "quiz_results.txt");
            Warnings = new List<string>();
        }

        // The separator character cannot be used inside saved text.
        public static string Clean(string text)
        {
            return (text ?? "").Replace(Separator, '/').Trim();
        }

        // Usernames are also saved in comma-separated class lists, so commas are removed.
        public static string CleanName(string text)
        {
            return Clean(text).Replace(',', '_');
        }

        public bool StudentsFileExists() { return File.Exists(studentsPath); }
        public bool TeachersFileExists() { return File.Exists(teachersPath); }
        public bool ClassesFileExists() { return File.Exists(classesPath); }
        public bool ModulesFileExists() { return File.Exists(modulesPath); }
        public bool QuestionsFileExists() { return File.Exists(questionsPath); }
        public bool ResultsFileExists() { return File.Exists(resultsPath); }

        // ---------- Loading ----------

        public List<StudentAccount> LoadStudents()
        {
            List<StudentAccount> list = new List<StudentAccount>();
            foreach (string line in ReadDataLines(studentsPath))
            {
                string[] p = line.Split(Separator);
                int grade;
                if ((p.Length == 3 || p.Length == 4) && p[0].Length > 0 && p[1].Length > 0 &&
                    int.TryParse(p[2], out grade) && grade >= 1 && grade <= 6)
                    list.Add(StudentAccount.FromSavedData(p[0], p[1], grade,
                        p.Length == 4 ? p[3] : ""));
                else
                    Warnings.Add("students.txt: skipped a damaged line.");
            }
            return list;
        }

        public List<TeacherAccount> LoadTeachers()
        {
            List<TeacherAccount> list = new List<TeacherAccount>();
            foreach (string line in ReadDataLines(teachersPath))
            {
                string[] p = line.Split(Separator);
                int grade;
                if (p.Length == 3 && p[0].Length > 0 && p[1].Length > 0 &&
                    int.TryParse(p[2], out grade) && grade >= 1 && grade <= 6)
                    list.Add(TeacherAccount.FromSavedData(p[0], p[1], grade));
                else
                    Warnings.Add("teachers.txt: skipped a damaged line.");
            }
            return list;
        }

        // Each line: class name | teacher username | grade | enrolled students (comma separated)
        public List<ClassRoom> LoadClasses()
        {
            List<ClassRoom> list = new List<ClassRoom>();
            foreach (string line in ReadDataLines(classesPath))
            {
                string[] p = line.Split(Separator);
                int grade;
                if (p.Length == 4 && p[0].Length > 0 && p[1].Length > 0 &&
                    int.TryParse(p[2], out grade) && grade >= 1 && grade <= 6)
                {
                    ClassRoom room = new ClassRoom(p[0], p[1], grade);
                    foreach (string name in p[3].Split(','))
                        if (name.Trim().Length > 0) room.Enroll(name.Trim());
                    list.Add(room);
                }
                else
                    Warnings.Add("classes.txt: skipped a damaged line.");
            }
            return list;
        }

        public List<LearningModule> LoadModules()
        {
            List<LearningModule> list = new List<LearningModule>();
            foreach (string line in ReadDataLines(modulesPath))
            {
                string[] p = line.Split(Separator);
                int grade;
                if (p.Length == 5 && int.TryParse(p[0], out grade) && grade >= 1 && grade <= 6)
                    list.Add(new LearningModule(grade, p[1], p[2], p[3], p[4]));
                else
                    Warnings.Add("modules.txt: skipped a damaged line.");
            }
            return list;
        }

        // New format: grade|level|category|question|A|B|C|answer (8 parts).
        // Older files have no level (7 parts); those questions are loaded as "Average".
        public List<CyberSafetyQuestion> LoadQuestions()
        {
            List<CyberSafetyQuestion> list = new List<CyberSafetyQuestion>();
            foreach (string line in ReadDataLines(questionsPath))
            {
                string[] p = line.Split(Separator);
                int grade;
                bool hasLevel = p.Length == 8;
                if ((p.Length == 8 || p.Length == 7) && int.TryParse(p[0], out grade) &&
                    grade >= 1 && grade <= 6)
                {
                    int o = hasLevel ? 1 : 0;
                    string level = hasLevel ? CyberSafetyQuestion.NormalizeLevel(p[1]) : "Average";
                    string answer = p[6 + o];
                    if (level != null && answer.Length == 1 && "ABCabc".IndexOf(answer[0]) >= 0)
                    {
                        list.Add(new CyberSafetyQuestion(grade, level, p[1 + o], p[2 + o],
                            p[3 + o], p[4 + o], p[5 + o], answer[0]));
                        continue;
                    }
                }
                Warnings.Add("questions.txt: skipped a damaged line.");
            }
            return list;
        }

        // New format: username|grade|score|total|date|level (6 parts).
        // Older files have no level (5 parts); those results are shown as "Mixed".
        public List<QuizResult> LoadResults()
        {
            List<QuizResult> list = new List<QuizResult>();
            if (!File.Exists(resultsPath)) return list;

            foreach (string line in ReadDataLines(resultsPath))
            {
                string[] p = line.Split(Separator);
                int grade, score, total;
                DateTime date;
                if ((p.Length == 5 || p.Length == 6) && int.TryParse(p[1], out grade) &&
                    int.TryParse(p[2], out score) && int.TryParse(p[3], out total) &&
                    DateTime.TryParseExact(p[4], DateFormat, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out date))
                {
                    string level = p.Length == 6 ? CyberSafetyQuestion.NormalizeLevel(p[5]) : null;
                    if (level == null) level = "Mixed";
                    list.Add(new QuizResult(p[0], grade, level, score, total, date));
                }
                else
                    Warnings.Add("quiz_results.txt: skipped a damaged line.");
            }
            return list;
        }

        // ---------- Saving ----------

        public bool SaveStudents(List<StudentAccount> students)
        {
            List<string> lines = new List<string>();
            foreach (StudentAccount s in students)
                lines.Add(s.Username + Separator + s.PasswordHash + Separator + s.GradeLevel +
                    Separator + s.IdNumberHash);
            return WriteAllLines(studentsPath, lines);
        }

        public bool SaveTeachers(List<TeacherAccount> teachers)
        {
            List<string> lines = new List<string>();
            foreach (TeacherAccount t in teachers)
                lines.Add(t.Username + Separator + t.PasswordHash + Separator + t.GradeLevel);
            return WriteAllLines(teachersPath, lines);
        }

        public bool SaveClasses(List<ClassRoom> classes)
        {
            List<string> lines = new List<string>();
            foreach (ClassRoom c in classes)
                lines.Add(c.Name + Separator + c.TeacherUsername + Separator + c.GradeLevel +
                    Separator + string.Join(",", c.EnrolledStudents.ToArray()));
            return WriteAllLines(classesPath, lines);
        }

        public bool SaveModules(List<LearningModule> modules)
        {
            List<string> lines = new List<string>();
            foreach (LearningModule m in modules)
                lines.Add(m.GradeLevel + "" + Separator + m.Category + Separator + m.Title +
                    Separator + m.Description + Separator + m.SafetyAction);
            return WriteAllLines(modulesPath, lines);
        }

        public bool SaveQuestions(List<CyberSafetyQuestion> questions)
        {
            List<string> lines = new List<string>();
            foreach (CyberSafetyQuestion q in questions)
                lines.Add(q.GradeLevel + "" + Separator + q.Difficulty + Separator + q.Category +
                    Separator + q.Question + Separator + q.ChoiceA + Separator + q.ChoiceB +
                    Separator + q.ChoiceC + Separator + q.CorrectAnswer);
            return WriteAllLines(questionsPath, lines);
        }

        private string ResultLine(QuizResult r)
        {
            return r.Username + Separator + r.GradeLevel + Separator + r.Score +
                Separator + r.Total + Separator +
                r.DateTaken.ToString(DateFormat, CultureInfo.InvariantCulture) +
                Separator + r.Difficulty;
        }

        // Writes the whole results list (used when the sample records are first created).
        public bool SaveResults(List<QuizResult> results)
        {
            List<string> lines = new List<string>();
            foreach (QuizResult r in results)
                lines.Add(ResultLine(r));
            return WriteAllLines(resultsPath, lines);
        }

        // Adds one quiz attempt to the end of the results file.
        public bool AppendResult(QuizResult r)
        {
            try
            {
                EnsureFolder();
                File.AppendAllText(resultsPath, ResultLine(r) + Environment.NewLine);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // Writes a readable summary report and returns the file location.
        public bool ExportReport(List<QuizResult> results, int grade, out string path)
        {
            path = Path.Combine(folder, "quiz_report_grade" + grade + ".txt");
            List<string> lines = new List<string>();
            lines.Add("ONLINE SCAM AWARENESS AND PREVENTION SYSTEM - QUIZ REPORT (GRADE " + grade + ")");
            lines.Add("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            lines.Add("Total quiz attempts: " + results.Count);
            lines.Add("");
            lines.Add(string.Format("{0,-18} {1,-8} {2,-10} {3,-8} {4,-9} {5}",
                "Username", "Grade", "Level", "Score", "Percent", "Date"));
            lines.Add(new string('─', 72));

            foreach (QuizResult r in results)
                lines.Add(string.Format("{0,-18} {1,-8} {2,-10} {3,-8} {4,-9} {5:yyyy-MM-dd HH:mm}",
                    r.Username, r.GradeLevel, r.Difficulty, r.Score + "/" + r.Total,
                    r.Percentage.ToString("F1") + "%", r.DateTaken));

            lines.Add("");
            lines.Add("AVERAGE SCORE");
            int gradeCount;
            double gradeAverage = ResultStats.AverageForGrade(results, grade, out gradeCount);
            if (gradeCount > 0)
                lines.Add("Grade " + grade + ": " + gradeAverage.ToString("F1") +
                    "% (" + gradeCount + " attempt/s)");
            else
                lines.Add("Grade " + grade + ": no attempts yet");

            lines.Add("");
            lines.Add("AVERAGE SCORE PER YEAR");
            int lastYear = ResultStats.LatestYear(results);
            for (int year = lastYear - 2; year <= lastYear; year++)
            {
                int count;
                double average = ResultStats.AverageForYear(results, year, out count);
                if (count > 0)
                    lines.Add(year + ": " + average.ToString("F1") + "% (" + count + " attempt/s)");
                else
                    lines.Add(year + ": no attempts");
            }
            return WriteAllLines(path, lines);
        }

        // ---------- Helpers ----------

        private void EnsureFolder()
        {
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
        }

        private bool WriteAllLines(string path, List<string> lines)
        {
            try
            {
                EnsureFolder();
                File.WriteAllLines(path, lines.ToArray());
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private List<string> ReadDataLines(string path)
        {
            List<string> lines = new List<string>();
            try
            {
                foreach (string line in File.ReadAllLines(path))
                    if (!string.IsNullOrWhiteSpace(line)) lines.Add(line);
            }
            catch (IOException)
            {
                Warnings.Add("Could not read " + Path.GetFileName(path) + ".");
            }
            catch (UnauthorizedAccessException)
            {
                Warnings.Add("No permission to read " + Path.GetFileName(path) + ".");
            }
            return lines;
        }
    }

    public class OnlineScamAwarenessSystem
    {
        private List<TeacherAccount> teachers;
        private List<StudentAccount> students;
        private List<ClassRoom> classes;
        private List<LearningModule> modules;
        private List<ThreatExample> examples;
        private List<CyberSafetyQuestion> questions;
        private List<QuizResult> results;
        private FileManager fileManager;
        private bool modulesChanged;
        private bool questionsChanged;

        public OnlineScamAwarenessSystem()
        {
            fileManager = new FileManager();
            examples = new List<ThreatExample>();
            LoadThreatExamples();

            // Data is loaded from files. If a file does not exist yet (first run),
            // the default data is created and saved.
            if (fileManager.StudentsFileExists())
                students = fileManager.LoadStudents();
            else
            {
                students = new List<StudentAccount>();
                SeedStudents();
                fileManager.SaveStudents(students);
            }

            if (fileManager.TeachersFileExists())
                teachers = fileManager.LoadTeachers();
            else
            {
                teachers = new List<TeacherAccount>();
                SeedTeachers();
                fileManager.SaveTeachers(teachers);
            }

            if (fileManager.ClassesFileExists())
                classes = fileManager.LoadClasses();
            else
            {
                classes = new List<ClassRoom>();
                SeedClasses();
                fileManager.SaveClasses(classes);
            }

            // Saved lessons and questions are loaded first. Then any default lesson or
            // question that is not yet in the list is added, so old data files are
            // updated automatically without losing what the teacher added.
            modules = fileManager.ModulesFileExists()
                ? fileManager.LoadModules() : new List<LearningModule>();
            LoadLearningModules();
            if (modulesChanged && fileManager.Warnings.Count == 0)
                fileManager.SaveModules(modules);

            questions = fileManager.QuestionsFileExists()
                ? fileManager.LoadQuestions() : new List<CyberSafetyQuestion>();
            LoadQuestions();
            if (questionsChanged && fileManager.Warnings.Count == 0)
                fileManager.SaveQuestions(questions);

            // The first run creates 20 sample quiz records (2024 to 2026) for the table and chart.
            if (fileManager.ResultsFileExists())
                results = fileManager.LoadResults();
            else
            {
                results = new List<QuizResult>();
                SeedResults();
                fileManager.SaveResults(results);
            }
        }

        public void Run()
        {
            if (fileManager.Warnings.Count > 0)
            {
                PrintColor("Some saved data could not be loaded:", ConsoleColor.Red);
                foreach (string warning in fileManager.Warnings)
                    Console.WriteLine("- " + warning);
                Pause();
            }

            bool running = true;
            while (running)
            {
                Console.Clear();
                Header();
                Console.WriteLine("1. Login Account");
                Console.WriteLine("2. Create an Account");
                Console.WriteLine("3. Exit");
                Console.Write("Choose an option: ");
                string choice = Console.ReadLine();

                if (choice == "1") Login();
                else if (choice == "2") CreateAccount();
                else if (choice == "3") running = false;
                else Message("Invalid option. Please choose 1 to 3.");
            }
            Console.WriteLine("Thank you for using the system.");
        }

        private void Header()
        {
            string text = "ONLINE SCAM AWARENESS AND PREVENTION SYSTEM";
            int inner = 60;
            int left = (inner - text.Length) / 2;
            ConsoleStyle.Set(ConsoleColor.Cyan);
            Console.WriteLine("┌" + new string('─', inner) + "┐");
            Console.WriteLine("│" + new string(' ', left) + text +
                new string(' ', inner - left - text.Length) + "│");
            Console.WriteLine("└" + new string('─', inner) + "┘");
            ConsoleStyle.Reset();
        }

        // ---------- Login and account creation ----------

        // Reads a password and masks it with asterisks.
        // Interactive terminals use ReadKey(true), which does not echo typed characters.
        // Redirected browser terminals may only support ReadLine; in that case,
        // clear the echoed input line immediately after Enter and replace it with stars.
        private string ReadPassword(string label)
        {
            Console.Write(label + " ");
            StringBuilder password = new StringBuilder();

            if (!Console.IsInputRedirected)
            {
                try
                {
                    while (true)
                    {
                        ConsoleKeyInfo key = Console.ReadKey(true);

                        if (key.Key == ConsoleKey.Enter)
                        {
                            Console.WriteLine();
                            break;
                        }
                        else if (key.Key == ConsoleKey.Backspace)
                        {
                            if (password.Length > 0)
                            {
                                password.Length--;
                                Console.Write("\b \b");
                            }
                        }
                        else if (!char.IsControl(key.KeyChar))
                        {
                            password.Append(key.KeyChar);
                            Console.Write("*");
                        }
                    }

                    return password.ToString();
                }
                catch (InvalidOperationException)
                {
                    // Continue with the redirected-input method below.
                }
                catch (IOException)
                {
                    // Continue with the redirected-input method below.
                }
            }

            // Some browser terminals echo ReadLine input. Clear that line as soon
            // as Enter is pressed, then display only the masked password.
            string enteredPassword = Console.ReadLine() ?? "";
            Console.Write("\u001b[1A\r\u001b[2K");
            Console.Write(label + " ");
            for (int i = 0; i < enteredPassword.Length; i++)
                Console.Write("*");
            Console.WriteLine();

            return enteredPassword;
        }

        // Students choose username and password or ID number (example: 25-0946-159).
        // Teachers log in with a username and password.
        private void Login()
        {
            Console.Clear();
            Title("=== LOGIN ===");
            Console.WriteLine("1. Student");
            Console.WriteLine("2. Teacher");
            Console.WriteLine("3. Back");
            Console.Write("Choose an option: ");
            string choice = Console.ReadLine();

            if (choice == "1") StudentLogin();
            else if (choice == "2") TeacherLogin();
            else if (choice != "3") Message("Invalid option. Please choose 1 to 3.");
        }

        // The ID number has 9 digits written like 25-0946-159. Typing it without dashes also works.
        private string NormalizeStudentId(string text)
        {
            string digits = (text ?? "").Replace("-", "").Replace(" ", "").Trim();
            if (digits.Length != 9) return null;
            foreach (char c in digits)
                if (c < '0' || c > '9') return null;
            return digits.Substring(0, 2) + "-" + digits.Substring(2, 4) + "-" + digits.Substring(6, 3);
        }

        private bool StudentIdExists(string idNumber)
        {
            foreach (StudentAccount student in students)
                if (student.CheckIdNumber(idNumber)) return true;
            return false;
        }

        // The student chooses how to log in: username and password, or ID number.
        private void StudentLogin()
        {
            Console.Clear();
            Title("=== STUDENT LOGIN ===");
            Console.WriteLine("1. Enter username and password");
            Console.WriteLine("2. Enter ID number");
            Console.WriteLine("3. Back");
            Console.Write("Choose an option: ");
            string choice = Console.ReadLine();

            if (choice == "1") StudentLoginWithPassword();
            else if (choice == "2") StudentLoginWithId();
            else if (choice != "3") Message("Invalid option. Please choose 1 to 3.");
        }

        private void StudentLoginWithPassword()
        {
            Console.Clear();
            Title("=== STUDENT LOGIN: USERNAME AND PASSWORD ===");
            Console.Write("Username: ");
            string username = (Console.ReadLine() ?? "").Trim();
            string password = ReadPassword("Password:");

            foreach (StudentAccount student in students)
            {
                if (student.Username.Equals(username, StringComparison.OrdinalIgnoreCase)
                    && student.CheckPassword(password))
                {
                    StudentMenu(student);
                    return;
                }
            }

            Message("Invalid username or password.");
        }

        private void StudentLoginWithId()
        {
            Console.Clear();
            Title("=== STUDENT LOGIN: ID NUMBER ===");
            Console.Write("Enter ID number: ");
            string idNumber = NormalizeStudentId(Console.ReadLine());

            if (idNumber == null)
            {
                Message("Invalid ID number. It must have 9 digits, like 25-0946-159.");
                return;
            }

            foreach (StudentAccount student in students)
            {
                if (student.CheckIdNumber(idNumber))
                {
                    StudentMenu(student);
                    return;
                }
            }

            Message("Invalid ID number. No student account was found.");
        }

        private void TeacherLogin()
        {
            Console.Clear();
            Title("=== TEACHER LOGIN ===");
            Console.Write("Username: ");
            string username = (Console.ReadLine() ?? "").Trim();
            string password = ReadPassword("Password:");

            foreach (TeacherAccount teacher in teachers)
            {
                if (teacher.Username.Equals(username, StringComparison.OrdinalIgnoreCase)
                    && teacher.CheckPassword(password))
                {
                    TeacherMenu(teacher);
                    return;
                }
            }

            Message("Invalid username or password.");
        }

        // The user chooses Student or Teacher, then picks the grade they belong to.
        private void CreateAccount()
        {
            Console.Clear();
            Title("=== CREATE AN ACCOUNT ===");
            Console.WriteLine("1. Student Account");
            Console.WriteLine("2. Teacher Account");
            Console.WriteLine("3. Back");
            Console.Write("Choose account type: ");
            string choice = Console.ReadLine();

            if (choice == "1") CreateStudentAccount();
            else if (choice == "2") CreateTeacherAccount();
            else if (choice != "3") Message("Invalid option. Please choose 1 to 3.");
        }

        private bool UsernameExists(string username)
        {
            foreach (TeacherAccount t in teachers)
                if (t.Username.Equals(username, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (StudentAccount s in students)
                if (s.Username.Equals(username, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // A student has a username and password, and also an ID number. Either one can be used to log in.
        private void CreateStudentAccount()
        {
            Console.Clear();
            Title("=== CREATE STUDENT ACCOUNT ===");
            Console.Write("Enter username: ");
            string username = FileManager.CleanName(Console.ReadLine());

            if (string.IsNullOrWhiteSpace(username))
            {
                Message("Username cannot be empty.");
                return;
            }
            if (UsernameExists(username))
            {
                Message("That username already exists.");
                return;
            }

            string password = ReadPassword("Enter password:");
            if (string.IsNullOrWhiteSpace(password))
            {
                Message("Invalid password. Account was not created.");
                return;
            }

            Console.Write("Enter ID number (example 25-0946-159): ");
            string idNumber = NormalizeStudentId(Console.ReadLine());
            if (idNumber == null)
            {
                Message("Invalid ID number. It must have 9 digits, like 25-0946-159.");
                return;
            }
            if (StudentIdExists(idNumber))
            {
                Message("That ID number is already registered.");
                return;
            }

            Console.WriteLine();
            Console.WriteLine("Which grade are you in?");
            for (int g = 1; g <= 6; g++)
                Console.WriteLine(g + ". Grade " + g + " Student");
            Console.Write("Choose grade (1-6): ");
            int grade;

            if (!int.TryParse(Console.ReadLine(), out grade) || grade < 1 || grade > 6)
            {
                Message("Invalid grade level. Account was not created.");
                return;
            }

            students.Add(new StudentAccount(username, password, idNumber, grade));
            if (fileManager.SaveStudents(students))
                Message("Student account created and saved successfully.");
            else
                Message("Account created, but it could not be saved to the file.");
        }

        // The teacher also chooses which grade they teach (Teacher 1 up to Teacher 6).
        private void CreateTeacherAccount()
        {
            Console.Clear();
            Title("=== CREATE TEACHER ACCOUNT ===");
            Console.Write("Enter username: ");
            string username = FileManager.CleanName(Console.ReadLine());

            if (string.IsNullOrWhiteSpace(username))
            {
                Message("Username cannot be empty.");
                return;
            }
            if (UsernameExists(username))
            {
                Message("That username already exists.");
                return;
            }

            string password = ReadPassword("Enter password:");
            if (string.IsNullOrWhiteSpace(password))
            {
                Message("Invalid password. Account was not created.");
                return;
            }

            Console.WriteLine();
            Console.WriteLine("Which grade do you teach?");
            for (int g = 1; g <= 6; g++)
                Console.WriteLine(g + ". Grade " + g + " Teacher");
            Console.Write("Choose grade (1-6): ");
            int grade;
            if (!int.TryParse(Console.ReadLine(), out grade) || grade < 1 || grade > 6)
            {
                Message("Invalid grade level. Account was not created.");
                return;
            }

            teachers.Add(new TeacherAccount(username, password, grade));
            if (fileManager.SaveTeachers(teachers))
                Message("Teacher account created and saved successfully.");
            else
                Message("Account created, but it could not be saved to the file.");
        }

        // ---------- Small helpers for teachers, classes and students ----------

        private List<TeacherAccount> TeachersByGrade()
        {
            List<TeacherAccount> list = new List<TeacherAccount>();
            for (int grade = 1; grade <= 6; grade++)
                foreach (TeacherAccount t in teachers)
                    if (t.GradeLevel == grade) list.Add(t);
            return list;
        }

        private List<ClassRoom> ClassesOf(string teacherUsername)
        {
            List<ClassRoom> list = new List<ClassRoom>();
            foreach (ClassRoom c in classes)
                if (c.TeacherUsername.Equals(teacherUsername, StringComparison.OrdinalIgnoreCase))
                    list.Add(c);
            return list;
        }

        // Every student who may enter the class (same grade or enrolled).
        private List<StudentAccount> StudentsOf(ClassRoom room)
        {
            List<StudentAccount> list = new List<StudentAccount>();
            foreach (StudentAccount s in students)
                if (room.CanEnter(s)) list.Add(s);
            return list;
        }

        private StudentAccount FindStudentById(string idNumber)
        {
            foreach (StudentAccount s in students)
                if (s.CheckIdNumber(idNumber)) return s;
            return null;
        }

        private StudentAccount FindStudent(string username)
        {
            foreach (StudentAccount s in students)
                if (s.Username.Equals(username, StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }

        // ---------- Student side ----------

        // Set to true when the student chooses Logout from any student screen.
        private bool studentLoggedOut;

        private void StudentMenu(StudentAccount student)
        {
            studentLoggedOut = false;
            bool active = true;
            while (active)
            {
                Console.Clear();
                Title("=== STUDENT MENU ===");
                Console.WriteLine("Welcome, " + student.Username);
                Console.WriteLine("Grade Level: " + student.GradeLevel);
                Console.WriteLine(new string('─', 47));
                Console.WriteLine("1. View Teachers and Classes");
                Console.WriteLine("2. Logout");
                Console.Write("Choose an option: ");

                switch (Console.ReadLine())
                {
                    case "1":
                        StudentViewTeachers(student);
                        if (studentLoggedOut) active = false;
                        break;
                    case "2": active = false; break;
                    default: Message("Invalid option."); break;
                }
            }
        }

        // The student first sees all teacher accounts (Teacher 1 up to Teacher 6).
        private void StudentViewTeachers(StudentAccount student)
        {
            // A student only sees the teachers of their own grade.
            List<TeacherAccount> list = new List<TeacherAccount>();
            foreach (TeacherAccount t in TeachersByGrade())
                if (t.GradeLevel == student.GradeLevel) list.Add(t);

            if (list.Count == 0)
            {
                Message("There is no Grade " + student.GradeLevel + " teacher account yet.");
                return;
            }

            while (true)
            {
                Console.Clear();
                Title("=== TEACHERS ===");
                Console.WriteLine("You are a Grade " + student.GradeLevel + " student.");
                Console.WriteLine("You can only enter the classes of your own grade's teacher.");
                Console.WriteLine("Your teacher must enroll you in a class before you can enter it.");
                Console.WriteLine("Teachers of other grades are hidden.");
                Console.WriteLine();

                List<string[]> rows = new List<string[]>();
                for (int i = 0; i < list.Count; i++)
                {
                    TeacherAccount t = list[i];
                    int total = 0, allowed = 0;
                    foreach (ClassRoom c in ClassesOf(t.Username))
                    {
                        total++;
                        if (c.CanEnter(student)) allowed++;
                    }
                    rows.Add(new string[] { (i + 1).ToString(), t.Username,
                        "Grade " + t.GradeLevel + " Teacher", total.ToString(), allowed.ToString() });
                }
                ConsoleTable.Print(
                    new string[] { "No.", "Teacher account", "Handles", "Classes", "You can enter" },
                    new int[] { 4, 18, 18, 8, 13 }, rows, null);

                Console.Write("Enter a teacher number to see the classes (0 = back): ");
                int pick;
                if (!int.TryParse(Console.ReadLine(), out pick) || pick < 0 || pick > list.Count)
                {
                    Message("Invalid option.");
                    continue;
                }
                if (pick == 0) return;
                TeacherAccount chosen = list[pick - 1];

                // A student can only go into the teacher of their own grade.
                if (chosen.GradeLevel != student.GradeLevel)
                {
                    Message("Access denied. You are a Grade " + student.GradeLevel +
                        " student, and you cannot enter the classes of a Grade " +
                        chosen.GradeLevel + " teacher.");
                    continue;
                }

                StudentViewClasses(student, chosen);
                if (studentLoggedOut) return;
            }
        }

        // Shows the classes of one teacher and checks if the student may enter.
        private void StudentViewClasses(StudentAccount student, TeacherAccount teacher)
        {
            while (true)
            {
                List<ClassRoom> list = ClassesOf(teacher.Username);
                if (list.Count == 0)
                {
                    Message("This teacher has not created a class yet.");
                    return;
                }

                Console.Clear();
                Title("=== CLASSES OF " + teacher.Username.ToUpper() +
                    " (GRADE " + teacher.GradeLevel + " TEACHER) ===");
                Console.WriteLine();

                List<string[]> rows = new List<string[]>();
                List<ConsoleColor?> colors = new List<ConsoleColor?>();
                for (int i = 0; i < list.Count; i++)
                {
                    ClassRoom c = list[i];
                    string access;
                    if (c.GradeLevel != student.GradeLevel) access = "Locked (other grade)";
                    else if (!c.CanEnter(student)) access = "Not enrolled yet";
                    else access = "Allowed (enrolled)";

                    rows.Add(new string[] { (i + 1).ToString(), c.Name,
                        "Grade " + c.GradeLevel, StudentsOf(c).Count.ToString(), access });
                    colors.Add(c.CanEnter(student) ? ConsoleColor.Green : ConsoleColor.DarkGray);
                }
                ConsoleTable.Print(
                    new string[] { "No.", "Class", "Grade", "Students", "Your access" },
                    new int[] { 4, 24, 8, 8, 20 }, rows, colors.ToArray());

                Console.Write("Enter a class number to join the class (0 = back): ");
                int pick;
                if (!int.TryParse(Console.ReadLine(), out pick) || pick < 0 || pick > list.Count)
                {
                    Message("Invalid option.");
                    continue;
                }
                if (pick == 0) return;

                ClassRoom room = list[pick - 1];
                if (!room.CanEnter(student))
                {
                    if (room.GradeLevel != student.GradeLevel)
                        Message("Access denied. This is a Grade " + room.GradeLevel +
                            " class, and you cannot enter it.");
                    else
                        Message("Access denied. You are not enrolled in this class yet. " +
                            "Ask " + teacher.Username + " to enroll you.");
                    continue;
                }
                StudentClassMenu(student, room);
                if (studentLoggedOut) return;
            }
        }

        // Inside a class: lessons, quiz, and history.
        private void StudentClassMenu(StudentAccount student, ClassRoom room)
        {
            bool active = true;
            while (active)
            {
                Console.Clear();
                Title("=== CLASS: " + room.Name + " ===");
                Console.WriteLine("Teacher: " + room.TeacherUsername + "    Class grade: " + room.GradeLevel);
                Console.WriteLine(new string('─', 47));
                Console.WriteLine("1. View Lessons");
                Console.WriteLine("2. Take Quiz");
                Console.WriteLine("3. View My Quiz History");
                Console.WriteLine("4. Back");
                Console.Write("Choose an option: ");

                switch (Console.ReadLine())
                {
                    case "1":
                        StudentLessonsMenu(student, room);
                        if (studentLoggedOut) active = false;
                        break;
                    case "2": ChooseQuizLevel(student, room); break;
                    case "3": DisplayMyResults(student); break;
                    case "4": active = false; break;
                    default: Message("Invalid option."); break;
                }
            }
        }

        // Opens after the student chooses "View Lessons" inside a class.
        private void StudentLessonsMenu(StudentAccount student, ClassRoom room)
        {
            bool active = true;
            while (active)
            {
                Console.Clear();
                Title("=== LESSONS: " + room.Name + " ===");
                Console.WriteLine(new string('─', 47));
                Console.WriteLine("1. Module");
                Console.WriteLine("2. Explore Cybersecurity Threat Examples");
                Console.WriteLine("3. Learn How to Recognize Warning Signs");
                Console.WriteLine("4. View Online Safety Tips");
                Console.WriteLine("5. Back");
                Console.WriteLine("6. Logout");
                Console.Write("Choose an option: ");

                switch (Console.ReadLine())
                {
                    case "1": DisplayModulesForGrade(room.GradeLevel); break;
                    case "2": DisplayThreatExamples(); break;
                    case "3": DisplayWarningSigns(); break;
                    case "4": DisplaySafetyTips(); break;
                    case "5": active = false; break;
                    case "6":
                        studentLoggedOut = true;
                        active = false;
                        break;
                    default: Message("Invalid option."); break;
                }
            }
        }

        // ---------- Teacher side ----------

        private void TeacherMenu(TeacherAccount teacher)
        {
            bool active = true;
            while (active)
            {
                Console.Clear();
                Title("=== TEACHER MENU ===");
                Console.WriteLine("Welcome, " + teacher.Username + " (Grade " + teacher.GradeLevel + " Teacher)");
                Console.WriteLine(new string('─', 47));
                Console.WriteLine("1. Create Class");
                Console.WriteLine("2. Enroll Student in Class");
                Console.WriteLine("3. Remove Student from Class");
                Console.WriteLine("4. Update Class Name");
                Console.WriteLine("5. Delete Class");
                Console.WriteLine("6. View My Classes and Student List");
                Console.WriteLine("7. View My Students");
                Console.WriteLine("8. View My Grade Lessons");
                Console.WriteLine("9. Add Lesson");
                Console.WriteLine("10. View Cybersecurity Threat Examples");
                Console.WriteLine("11. View My Grade Quiz Questions");
                Console.WriteLine("12. Add Quiz Question");
                Console.WriteLine("13. View Quiz Results");
                Console.WriteLine("14. View Quiz Results Bar Chart");
                Console.WriteLine("15. Export Quiz Report to File");
                Console.WriteLine("16. Logout");
                Console.Write("Choose an option: ");

                switch (Console.ReadLine())
                {
                    case "1": CreateClass(teacher); break;
                    case "2": EnrollStudent(teacher); break;
                    case "3": RemoveStudentFromClass(teacher); break;
                    case "4": UpdateClassName(teacher); break;
                    case "5": DeleteClass(teacher); break;
                    case "6": ViewMyClasses(teacher); break;
                    case "7": DisplayStudents(teacher); break;
                    case "8": DisplayAllModules(teacher); break;
                    case "9": AddLearningModule(teacher); break;
                    case "10": DisplayThreatExamples(); break;
                    case "11": DisplayQuestionsByGrade(teacher); break;
                    case "12": AddQuizQuestion(teacher); break;
                    case "13": DisplayAllResults(teacher); break;
                    case "14": DisplayBarChart(teacher); break;
                    case "15": ExportReport(teacher); break;
                    case "16": active = false; break;
                    default: Message("Invalid option."); break;
                }
            }
        }

        // A class always has the same grade level as its teacher.
        private void CreateClass(TeacherAccount teacher)
        {
            Console.Clear();
            Title("=== CREATE CLASS ===");
            Console.WriteLine("Grade level of the class: " + teacher.GradeLevel);
            Console.Write("Class name: ");
            string name = FileManager.Clean(Console.ReadLine());

            if (string.IsNullOrWhiteSpace(name))
            {
                Message("Class name cannot be empty.");
                return;
            }
            foreach (ClassRoom c in ClassesOf(teacher.Username))
            {
                if (c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    Message("You already have a class with that name.");
                    return;
                }
            }

            classes.Add(new ClassRoom(name, teacher.Username, teacher.GradeLevel));
            if (fileManager.SaveClasses(classes))
                Message("Class created and saved successfully.");
            else
                Message("Class created, but it could not be saved to the file.");
        }

        // Teachers can enroll a student of any grade, which lets that student enter the class.
        private void EnrollStudent(TeacherAccount teacher)
        {
            Console.Clear();
            Title("=== ENROLL STUDENT IN CLASS ===");
            List<ClassRoom> mine = ClassesOf(teacher.Username);
            if (mine.Count == 0)
            {
                Message("You have no class yet. Create a class first.");
                return;
            }

            for (int i = 0; i < mine.Count; i++)
                Console.WriteLine((i + 1) + ". " + mine[i].Name);
            Console.Write("Choose a class number: ");
            int pick;
            if (!int.TryParse(Console.ReadLine(), out pick) || pick < 1 || pick > mine.Count)
            {
                Message("Invalid class number.");
                return;
            }
            ClassRoom room = mine[pick - 1];

            Console.Write("Student ID Number: ");
            string idNumber = NormalizeStudentId(Console.ReadLine());
            if (idNumber == null)
            {
                Message("Invalid ID number. It must have 9 digits, like 25-0946-159.");
                return;
            }

            StudentAccount found = FindStudentById(idNumber);
            if (found == null)
            {
                Message("Invalid ID number. There is no student with that ID number.");
                return;
            }
            if (room.IsEnrolled(found.Username))
            {
                Message("That student is already enrolled in this class.");
                return;
            }

            if (found.GradeLevel != room.GradeLevel)
            {
                Message("Invalid enrollment. " + found.Username + " is a Grade " + found.GradeLevel +
                    " student and cannot be enrolled in a Grade " + room.GradeLevel + " class.");
                return;
            }

            room.Enroll(found.Username);
            if (fileManager.SaveClasses(classes))
                Message(found.Username + " (Grade " + found.GradeLevel + ") was enrolled in " +
                    room.Name + " successfully.");
            else
                Message("Student enrolled, but it could not be saved to the file.");
        }

        // Asks the teacher to type Y before something is deleted.
        private bool Confirm(string question)
        {
            Console.Write(question + " (Y/N): ");
            string answer = (Console.ReadLine() ?? "").Trim();
            return answer.Equals("Y", StringComparison.OrdinalIgnoreCase);
        }

        // DELETE: removes one student's enrollment from a class and saves the file again.
        private void RemoveStudentFromClass(TeacherAccount teacher)
        {
            Console.Clear();
            Title("=== REMOVE STUDENT FROM CLASS ===");
            List<ClassRoom> mine = ClassesOf(teacher.Username);
            if (mine.Count == 0)
            {
                Message("You have no class yet. Create a class first.");
                return;
            }

            for (int i = 0; i < mine.Count; i++)
                Console.WriteLine((i + 1) + ". " + mine[i].Name);
            Console.Write("Choose a class number: ");
            int pick;
            if (!int.TryParse(Console.ReadLine(), out pick) || pick < 1 || pick > mine.Count)
            {
                Message("Invalid class number.");
                return;
            }
            ClassRoom room = mine[pick - 1];

            if (room.EnrolledStudents.Count == 0)
            {
                Message("No students are enrolled in this class yet.");
                return;
            }

            Console.Write("Student ID Number: ");
            string idNumber = NormalizeStudentId(Console.ReadLine());
            if (idNumber == null)
            {
                Message("Invalid ID number. It must have 9 digits, like 25-0946-159.");
                return;
            }

            StudentAccount found = FindStudentById(idNumber);
            if (found == null || !room.IsEnrolled(found.Username))
            {
                Message("Invalid ID number. That student is not enrolled in this class.");
                return;
            }

            if (!Confirm("Remove " + found.Username + " from " + room.Name + "?"))
            {
                Message("Nothing was removed.");
                return;
            }

            room.Unenroll(found.Username);
            if (fileManager.SaveClasses(classes))
                Message(found.Username + " was removed from " + room.Name + " successfully.");
            else
                Message("Student removed, but it could not be saved to the file.");
        }

        // UPDATE: changes the name of an existing class and saves the file again.
        private void UpdateClassName(TeacherAccount teacher)
        {
            Console.Clear();
            Title("=== UPDATE CLASS NAME ===");
            List<ClassRoom> mine = ClassesOf(teacher.Username);
            if (mine.Count == 0)
            {
                Message("You have no class yet. Create a class first.");
                return;
            }

            for (int i = 0; i < mine.Count; i++)
                Console.WriteLine((i + 1) + ". " + mine[i].Name);
            Console.Write("Choose a class number: ");
            int pick;
            if (!int.TryParse(Console.ReadLine(), out pick) || pick < 1 || pick > mine.Count)
            {
                Message("Invalid class number.");
                return;
            }
            ClassRoom room = mine[pick - 1];

            Console.WriteLine("Current name: " + room.Name);
            Console.Write("Enter the new class name: ");
            string newName = FileManager.Clean(Console.ReadLine());

            if (string.IsNullOrWhiteSpace(newName))
            {
                Message("Class name cannot be empty.");
                return;
            }
            foreach (ClassRoom c in mine)
            {
                if (c != room && c.Name.Equals(newName, StringComparison.OrdinalIgnoreCase))
                {
                    Message("You already have a class with that name.");
                    return;
                }
            }

            string oldName = room.Name;
            room.Rename(newName);
            if (fileManager.SaveClasses(classes))
                Message("Class name updated from " + oldName + " to " + newName + " successfully.");
            else
                Message("Class name updated, but it could not be saved to the file.");
        }

        // DELETE: removes a whole class (and its enrollments) and saves the file again.
        private void DeleteClass(TeacherAccount teacher)
        {
            Console.Clear();
            Title("=== DELETE CLASS ===");
            List<ClassRoom> mine = ClassesOf(teacher.Username);
            if (mine.Count == 0)
            {
                Message("You have no class yet. Create a class first.");
                return;
            }

            for (int i = 0; i < mine.Count; i++)
                Console.WriteLine((i + 1) + ". " + mine[i].Name + " (" +
                    mine[i].EnrolledStudents.Count + " enrolled)");
            Console.Write("Choose a class number to delete: ");
            int pick;
            if (!int.TryParse(Console.ReadLine(), out pick) || pick < 1 || pick > mine.Count)
            {
                Message("Invalid class number.");
                return;
            }
            ClassRoom room = mine[pick - 1];

            if (!Confirm("Delete " + room.Name + " and remove all its enrollments? This cannot be undone."))
            {
                Message("Nothing was deleted.");
                return;
            }

            classes.Remove(room);
            if (fileManager.SaveClasses(classes))
                Message("Class deleted successfully.");
            else
                Message("Class deleted, but it could not be saved to the file.");
        }

        // Lists the teacher's classes. The teacher can open one to see its student list.
        private void ViewMyClasses(TeacherAccount teacher)
        {
            while (true)
            {
                List<ClassRoom> mine = ClassesOf(teacher.Username);
                if (mine.Count == 0)
                {
                    Message("You have no class yet. Create a class first.");
                    return;
                }

                Console.Clear();
                Title("=== MY CLASSES ===");
                Console.WriteLine();
                List<string[]> rows = new List<string[]>();
                for (int i = 0; i < mine.Count; i++)
                    rows.Add(new string[] { (i + 1).ToString(), mine[i].Name,
                        "Grade " + mine[i].GradeLevel, StudentsOf(mine[i]).Count.ToString(),
                        mine[i].EnrolledStudents.Count.ToString() });
                ConsoleTable.Print(
                    new string[] { "No.", "Class", "Grade", "Students", "Enrolled" },
                    new int[] { 4, 26, 8, 8, 8 }, rows, null);

                Console.Write("Enter a class number to see the student list (0 = back): ");
                int pick;
                if (!int.TryParse(Console.ReadLine(), out pick) || pick < 0 || pick > mine.Count)
                {
                    Message("Invalid option.");
                    continue;
                }
                if (pick == 0) return;
                ShowStudentList(mine[pick - 1]);
            }
        }

        private void ShowStudentList(ClassRoom room)
        {
            List<string[]> rows = new List<string[]>();
            List<StudentAccount> list = StudentsOf(room);
            for (int i = 0; i < list.Count; i++)
                rows.Add(new string[] { (i + 1).ToString(), list[i].Username,
                    "Grade " + list[i].GradeLevel,
                    room.IsEnrolled(list[i].Username) ? "Enrolled" : "Same grade" });

            ShowTable("=== STUDENT LIST: " + room.Name + " ===",
                "Teacher: " + room.TeacherUsername + "    Class grade: " + room.GradeLevel,
                new string[] { "No.", "Username", "Grade", "How they joined" },
                new int[] { 4, 24, 8, 16 }, rows, null, 10,
                "No students can enter this class yet.");
        }

        // A teacher sees only the students of their own grade and the students they enrolled.
        private void DisplayStudents(TeacherAccount teacher)
        {
            List<string[]> rows = new List<string[]>();
            List<ClassRoom> mine = ClassesOf(teacher.Username);
            foreach (StudentAccount s in students)
            {
                bool enrolled = false;
                foreach (ClassRoom c in mine)
                    if (c.IsEnrolled(s.Username)) enrolled = true;

                if (s.GradeLevel == teacher.GradeLevel || enrolled)
                    rows.Add(new string[] { (rows.Count + 1).ToString(), s.Username,
                        "Grade " + s.GradeLevel,
                        enrolled ? "Enrolled" : "Not enrolled yet" });
            }

            ShowTable("=== MY STUDENTS (GRADE " + teacher.GradeLevel + ") ===", null,
                new string[] { "No.", "Username", "Grade", "Status" },
                new int[] { 4, 24, 8, 16 }, rows, null, 10,
                "No students yet.");
        }

        // Each teacher sees only the lessons of their own grade.
        private void DisplayAllModules(TeacherAccount teacher)
        {
            DisplayModulesForGrade(teacher.GradeLevel);
        }

        private void DisplayModulesForGrade(int grade)
        {
            List<string[]> rows = new List<string[]>();
            foreach (LearningModule m in modules)
                if (m.GradeLevel == grade)
                    rows.Add(new string[] { m.Category, m.Title, m.Description, m.SafetyAction });

            ShowTable("=== LEARNING MODULES - GRADE " + grade + " ===", null,
                new string[] { "Topic", "Lesson", "Explanation", "What to do" },
                new int[] { 13, 17, 30, 24 }, rows, null, 4,
                "No lessons are currently available for this grade.");
        }

        private void AddLearningModule(TeacherAccount teacher)
        {
            Console.Clear();
            Title("=== ADD LEARNING MODULE ===");
            int grade = teacher.GradeLevel;
            Console.WriteLine("Grade level: " + grade + " (your grade)");

            Console.Write("Category: ");
            string category = FileManager.Clean(Console.ReadLine());
            Console.Write("Lesson title: ");
            string title = FileManager.Clean(Console.ReadLine());
            Console.Write("Explanation: ");
            string description = FileManager.Clean(Console.ReadLine());
            Console.Write("Safety action: ");
            string action = FileManager.Clean(Console.ReadLine());

            if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(description) || string.IsNullOrWhiteSpace(action))
            {
                Message("All fields are required. The module was not added.");
                return;
            }

            modules.Add(new LearningModule(grade, category, title, description, action));
            if (fileManager.SaveModules(modules))
                Message("Learning module added and saved successfully.");
            else
                Message("Module added, but it could not be saved to the file.");
        }

        // Teachers can add quiz questions with a difficulty level, which are saved to a file.
        private void AddQuizQuestion(TeacherAccount teacher)
        {
            Console.Clear();
            Title("=== ADD QUIZ QUESTION ===");
            int grade = teacher.GradeLevel;
            Console.WriteLine("Grade level: " + grade + " (your grade)");

            Console.Write("Difficulty (1 = Easy, 2 = Average, 3 = Difficult): ");
            int levelNumber;
            if (!int.TryParse(Console.ReadLine(), out levelNumber) || levelNumber < 1 || levelNumber > 3)
            {
                Message("Please enter 1, 2, or 3 for the difficulty.");
                return;
            }
            string level = CyberSafetyQuestion.Levels[levelNumber - 1];

            Console.Write("Category: ");
            string category = FileManager.Clean(Console.ReadLine());
            Console.Write("Question: ");
            string question = FileManager.Clean(Console.ReadLine());
            Console.Write("Choice A: ");
            string choiceA = FileManager.Clean(Console.ReadLine());
            Console.Write("Choice B: ");
            string choiceB = FileManager.Clean(Console.ReadLine());
            Console.Write("Choice C: ");
            string choiceC = FileManager.Clean(Console.ReadLine());
            Console.Write("Correct answer (A, B, or C): ");
            string correct = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(question) ||
                string.IsNullOrWhiteSpace(choiceA) || string.IsNullOrWhiteSpace(choiceB) ||
                string.IsNullOrWhiteSpace(choiceC))
            {
                Message("All fields are required. The question was not added.");
                return;
            }

            char letter = string.IsNullOrWhiteSpace(correct) ? ' ' : char.ToUpper(correct.Trim()[0]);
            if (letter != 'A' && letter != 'B' && letter != 'C')
            {
                Message("The correct answer must be A, B, or C. The question was not added.");
                return;
            }

            questions.Add(new CyberSafetyQuestion(grade, level, category, question,
                choiceA, choiceB, choiceC, letter));
            if (fileManager.SaveQuestions(questions))
                Message("Quiz question added and saved successfully.");
            else
                Message("Question added, but it could not be saved to the file.");
        }

        // A teacher sees only the quiz questions of their own grade (Easy, Average, Difficult).
        private void DisplayQuestionsByGrade(TeacherAccount teacher)
        {
            List<string[]> rows = new List<string[]>();
            foreach (string level in CyberSafetyQuestion.Levels)
                foreach (CyberSafetyQuestion q in questions)
                    if (q.GradeLevel == teacher.GradeLevel && q.Difficulty == level)
                        rows.Add(new string[] { teacher.GradeLevel.ToString(), level, q.Category,
                            q.Question, q.CorrectAnswer.ToString() });

            ShowTable("=== GRADE " + teacher.GradeLevel + " QUIZ QUESTIONS ===", null,
                new string[] { "Grade", "Level", "Category", "Question", "Ans" },
                new int[] { 5, 9, 16, 46, 4 }, rows, null, 8,
                "No quiz questions yet.");
        }

        // The student chooses Easy, Average, or Difficult before the quiz starts.
        private void ChooseQuizLevel(StudentAccount student, ClassRoom room)
        {
            Console.Clear();
            Title("=== " + room.Name + " - QUIZ ===");
            Console.WriteLine("Choose a difficulty level:");
            Console.WriteLine("1. Easy");
            Console.WriteLine("2. Average");
            Console.WriteLine("3. Difficult");
            Console.WriteLine("4. Back");
            Console.Write("Choose an option: ");
            string pick = Console.ReadLine();

            if (pick == "4") return;
            if (pick != "1" && pick != "2" && pick != "3")
            {
                Message("Invalid option.");
                return;
            }
            TakeQuiz(student, room.GradeLevel, CyberSafetyQuestion.Levels[int.Parse(pick) - 1]);
        }

        // The quiz uses the questions of the class grade and the chosen level.
        private void TakeQuiz(StudentAccount student, int grade, string level)
        {
            Console.Clear();
            Title("=== GRADE " + grade + " CYBER SAFETY QUIZ - " + level.ToUpper() + " ===");
            Console.WriteLine("Choose A, B, or C.\n");
            int score = 0;
            int number = 1;

            foreach (CyberSafetyQuestion question in questions)
            {
                if (question.GradeLevel == grade && question.Difficulty == level)
                {
                    question.Display(number);
                    char answer = ReadChoice();

                    if (question.IsCorrect(answer))
                    {
                        PrintColor("Correct!\n", ConsoleColor.Green);
                        score++;
                    }
                    else
                        PrintColor("That is not correct. Review the lesson and try again next time.\n", ConsoleColor.Red);
                    number++;
                }
            }

            int total = number - 1;
            if (total == 0)
            {
                Message("No quiz questions are available for this level yet.");
                return;
            }

            Title("=== QUIZ RESULT ===");
            Console.WriteLine("Grade Level: " + grade + "    Difficulty: " + level);
            double percent = score * 100.0 / total;
            ConsoleColor scoreColor = percent >= 75 ? ConsoleColor.Green
                : (percent >= 50 ? ConsoleColor.Yellow : ConsoleColor.Red);
            PrintColor("Score: " + score + " out of " + total, scoreColor);

            // The result is stored in memory and saved to a file.
            QuizResult result = new QuizResult(student.Username, grade, level, score, total, DateTime.Now);
            results.Add(result);
            if (fileManager.AppendResult(result))
                PrintColor("Your result has been saved.", ConsoleColor.Green);
            else
                PrintColor("Warning: your result could not be saved to the file.", ConsoleColor.Red);
            Pause();
        }

        // Keeps asking until the student enters A, B, or C.
        private char ReadChoice()
        {
            while (true)
            {
                Console.Write("Your answer (A/B/C): ");
                string input = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(input))
                {
                    char c = char.ToUpper(input.Trim()[0]);
                    if (c == 'A' || c == 'B' || c == 'C') return c;
                }
                Console.WriteLine("Please enter A, B, or C.");
            }
        }

        // Shows the logged-in student's saved quiz attempts.
        private void DisplayMyResults(StudentAccount student)
        {
            List<string[]> rows = new List<string[]>();
            List<ConsoleColor?> colors = new List<ConsoleColor?>();
            int attempts = 0;
            double best = 0;

            foreach (QuizResult r in results)
            {
                if (r.Username.Equals(student.Username, StringComparison.OrdinalIgnoreCase))
                {
                    attempts++;
                    rows.Add(new string[] { attempts.ToString(), "Grade " + r.GradeLevel,
                        r.Difficulty, r.Score + "/" + r.Total,
                        r.Percentage.ToString("F1") + "%",
                        r.DateTaken.ToString("yyyy-MM-dd HH:mm") });
                    colors.Add(ResultColor(r));
                    if (r.Percentage > best) best = r.Percentage;
                }
            }

            string note = attempts == 0 ? null
                : "Attempts: " + attempts + "    Best score: " + best.ToString("F1") + "%";

            ShowTable("=== MY QUIZ HISTORY ===", note,
                new string[] { "No.", "Grade", "Level", "Score", "Percent", "Date" },
                new int[] { 4, 7, 10, 7, 8, 16 }, rows, colors.ToArray(), 10,
                "You have not taken a quiz yet.");
        }

        // Only the quiz results of the teacher's own grade.
        private List<QuizResult> ResultsOfGrade(int grade)
        {
            List<QuizResult> list = new List<QuizResult>();
            foreach (QuizResult r in results)
                if (r.GradeLevel == grade) list.Add(r);
            return list;
        }

        // Teacher view of the saved quiz attempts of their own grade.
        private void DisplayAllResults(TeacherAccount teacher)
        {
            List<QuizResult> data = ResultsOfGrade(teacher.GradeLevel);
            List<string[]> rows = new List<string[]>();
            List<ConsoleColor?> colors = new List<ConsoleColor?>();
            for (int i = 0; i < data.Count; i++)
            {
                QuizResult r = data[i];
                rows.Add(new string[] { (i + 1).ToString(), r.Username, "Grade " + r.GradeLevel,
                    r.Difficulty, r.Score + "/" + r.Total, r.Percentage.ToString("F1") + "%",
                    r.DateTaken.ToString("yyyy-MM-dd HH:mm") });
                colors.Add(ResultColor(r));
            }

            ShowTable("=== GRADE " + teacher.GradeLevel + " QUIZ RESULTS ===",
                "Total saved records: " + data.Count,
                new string[] { "No.", "Username", "Grade", "Level", "Score", "Percent", "Date" },
                new int[] { 4, 14, 7, 10, 6, 8, 16 }, rows, colors.ToArray(), 10,
                "No quiz results have been saved yet.");
        }

        // Bar chart of the average quiz score per year or difficulty level (teacher's own grade).
        private void DisplayBarChart(TeacherAccount teacher)
        {
            List<QuizResult> data = ResultsOfGrade(teacher.GradeLevel);
            if (data.Count == 0)
            {
                Message("No quiz results have been saved yet for your grade.");
                return;
            }

            Console.Clear();
            Title("=== GRADE " + teacher.GradeLevel + " QUIZ RESULTS BAR CHART ===");
            Console.WriteLine("1. Average score per year (last 3 years)");
            Console.WriteLine("2. Average score per difficulty level");
            Console.WriteLine("3. Back");
            Console.Write("Choose an option: ");
            string choice = Console.ReadLine();

            string title;
            string[] labels;
            double[] values;
            string[] notes;
            int count;

            if (choice == "1")
            {
                int last = ResultStats.LatestYear(data);
                title = "=== GRADE " + teacher.GradeLevel + " - AVERAGE QUIZ SCORE PER YEAR ===";
                labels = new string[3];
                values = new double[3];
                notes = new string[3];
                for (int i = 0; i < 3; i++)
                {
                    int year = last - 2 + i;
                    labels[i] = year.ToString();
                    values[i] = ResultStats.AverageForYear(data, year, out count);
                    notes[i] = count + " attempt/s";
                }
            }
            else if (choice == "2")
            {
                title = "=== GRADE " + teacher.GradeLevel + " - AVERAGE QUIZ SCORE PER LEVEL ===";
                labels = new string[3];
                values = new double[3];
                notes = new string[3];
                for (int i = 0; i < 3; i++)
                {
                    labels[i] = CyberSafetyQuestion.Levels[i];
                    values[i] = ResultStats.AverageForLevel(data, labels[i], out count);
                    notes[i] = count + " attempt/s";
                }
            }
            else
            {
                if (choice != "3") Message("Invalid option.");
                return;
            }

            Console.Clear();
            Title(title);
            Console.WriteLine("Total saved records: " + data.Count);
            Console.WriteLine("Each bar shows the average score (0% to 100%).");
            Console.WriteLine();
            ConsoleChart.DrawBars(labels, values, notes);
            Pause();
        }

        private void DisplayThreatExamples()
        {
            List<string[]> rows = new List<string[]>();
            foreach (ThreatExample e in examples)
                rows.Add(new string[] { e.Category, e.Example, e.WarningSign, e.SafeResponse });

            ShowTable("=== CYBERSECURITY THREAT EXAMPLES ===",
                "These prepared examples are fictional and for learning only.",
                new string[] { "Threat", "Example", "Warning sign", "Safe response" },
                new int[] { 12, 26, 24, 22 }, rows, null, 4,
                "No threat examples available.");
        }

        private void DisplayWarningSigns()
        {
            List<string[]> rows = new List<string[]>();
            rows.Add(new string[] { "Urgent messages", "A message pressures you to act immediately or threatens to block an account.", "Stop and verify through the official service." });
            rows.Add(new string[] { "Requests for private details", "Someone asks for a password, OTP, home address, or private photos.", "Do not share the information. Tell a trusted adult." });
            rows.Add(new string[] { "Unknown links or files", "A stranger sends a link or attachment that you were not expecting.", "Do not open it. Ask a trusted adult to check it." });
            rows.Add(new string[] { "Advance payment", "An offer asks you to pay first to receive a prize, job, or reward.", "Do not pay. Verify the offer before taking action." });
            rows.Add(new string[] { "Impersonation", "An account pretends to be a friend, teacher, company, or official.", "Confirm the person's identity using another trusted channel." });
            rows.Add(new string[] { "Unusual device behavior", "A device shows repeated pop-ups, unknown apps, or unexpected changes.", "Stop using suspicious apps and ask a trusted adult for help." });
            rows.Add(new string[] { "Hurtful messages", "Someone repeatedly sends embarrassing, threatening, or harmful messages.", "Do not retaliate. Save the messages and tell a trusted adult." });
            rows.Add(new string[] { "Suspicious public Wi-Fi", "A free network asks for an account password or personal information.", "Do not enter important account details on an untrusted network." });

            ShowTable("=== HOW TO RECOGNIZE WARNING SIGNS ===",
                "If something feels unsafe, stop and ask a trusted adult for help.",
                new string[] { "Warning sign", "What it may look like", "Safe response" },
                new int[] { 20, 43, 39 }, rows, null, 8,
                "No warning signs are currently available.");
        }

        private void ExportReport(TeacherAccount teacher)
        {
            string path;
            if (fileManager.ExportReport(ResultsOfGrade(teacher.GradeLevel), teacher.GradeLevel, out path))
                Message("Report saved to:\n" + path);
            else
                Message("The report file could not be created.");
        }

        private void DisplaySafetyTips()
        {
            List<string[]> rows = new List<string[]>();
            rows.Add(new string[] { "1", "Protect passwords and OTPs", "Keep passwords and verification codes private." });
            rows.Add(new string[] { "2", "Check links and files", "Ask a trusted adult before opening unfamiliar links or files." });
            rows.Add(new string[] { "3", "Protect personal information", "Do not share your home address, school, phone number, or private details online." });
            rows.Add(new string[] { "4", "Respond to cyberbullying", "Tell a trusted adult about hurtful or threatening messages." });
            rows.Add(new string[] { "5", "Use privacy settings", "Think carefully before posting photos, location, or personal information." });
            rows.Add(new string[] { "6", "Download safely", "Get apps and games only from trusted sources with adult guidance." });
            rows.Add(new string[] { "7", "Pay carefully", "Check with a trusted adult before making an online payment." });
            rows.Add(new string[] { "8", "Stay safe with online contacts", "Never meet an online contact without a trusted adult." });
            rows.Add(new string[] { "9", "Block and report", "Block and report suspicious or harmful accounts with adult help." });
            rows.Add(new string[] { "10", "Be respectful", "Communicate kindly and responsibly when using the internet." });
            rows.Add(new string[] { "11", "Check information", "Confirm news and announcements through trusted or official sources before sharing." });
            rows.Add(new string[] { "12", "Use public Wi-Fi carefully", "Avoid signing in to important accounts when using an untrusted public network." });
            rows.Add(new string[] { "13", "Keep devices updated", "Allow trusted updates and ask an adult before installing unfamiliar software." });

            ShowTable("=== ONLINE SAFETY TIPS ===", null,
                new string[] { "No.", "Safety topic", "What students should do" },
                new int[] { 4, 25, 55 }, rows, null, 7,
                "No safety tips are currently available.");
        }

        // Shows a table page by page, with a title and optional note on every page.
        private void ShowTable(string title, string note, string[] headers, int[] widths,
            List<string[]> rows, ConsoleColor?[] rowColors, int pageSize, string emptyMessage)
        {
            if (rows.Count == 0)
            {
                Console.Clear();
                Title(title);
                Console.WriteLine(emptyMessage);
                Pause();
                return;
            }

            int pages = (rows.Count + pageSize - 1) / pageSize;
            for (int page = 0; page < pages; page++)
            {
                Console.Clear();
                Title(title + (pages > 1 ? "  (Page " + (page + 1) + " of " + pages + ")" : ""));
                if (note != null) Console.WriteLine(note);
                Console.WriteLine();

                int start = page * pageSize;
                int count = Math.Min(pageSize, rows.Count - start);
                ConsoleColor?[] pageColors = null;
                if (rowColors != null)
                {
                    pageColors = new ConsoleColor?[count];
                    Array.Copy(rowColors, start, pageColors, 0, count);
                }
                ConsoleTable.Print(headers, widths, rows.GetRange(start, count), pageColors);
                Pause();
            }
        }

        // Green = 75% and above, yellow = 50-74%, red = below 50%.
        private ConsoleColor ResultColor(QuizResult r)
        {
            if (r.Percentage >= 75) return ConsoleColor.Green;
            if (r.Percentage >= 50) return ConsoleColor.Yellow;
            return ConsoleColor.Red;
        }

        // Adds a default lesson only if the same lesson is not in the list yet.
        private void AddModuleIfNew(LearningModule module)
        {
            foreach (LearningModule m in modules)
                if (m.GradeLevel == module.GradeLevel &&
                    m.Title.Equals(module.Title, StringComparison.OrdinalIgnoreCase))
                    return;
            modules.Add(module);
            modulesChanged = true;
        }

        // Adds a default question only if the same question is not in the list yet.
        // If it already exists (for example, from an older file), its level is updated.
        private void AddQuestionIfNew(CyberSafetyQuestion question)
        {
            foreach (CyberSafetyQuestion q in questions)
            {
                if (q.GradeLevel == question.GradeLevel &&
                    q.Question.Equals(question.Question, StringComparison.OrdinalIgnoreCase))
                {
                    if (q.Difficulty != question.Difficulty)
                    {
                        q.SetDifficulty(question.Difficulty);
                        questionsChanged = true;
                    }
                    return;
                }
            }
            questions.Add(question);
            questionsChanged = true;
        }

        // Default demonstration accounts, created only on the first run.
        // Demo students: grade1 to grade6, passwords pass1 to pass6,
        // ID numbers 24-0001-001 to 24-0006-006.
        private void SeedStudents()
        {
            for (int grade = 1; grade <= 6; grade++)
                students.Add(new StudentAccount("grade" + grade, "pass" + grade,
                    "24-000" + grade + "-00" + grade, grade));
        }

        // Teacher accounts teacher1 to teacher6 (passwords teach1 to teach6), created on the first run.
        private void SeedTeachers()
        {
            for (int grade = 1; grade <= 6; grade++)
                teachers.Add(new TeacherAccount("teacher" + grade, "teach" + grade, grade));
        }

        // One starting class for each teacher, created only on the first run.
        private void SeedClasses()
        {
            for (int grade = 1; grade <= 6; grade++)
            {
                ClassRoom room = new ClassRoom("Grade " + grade + " Cyber Safety", "teacher" + grade, grade);
                room.Enroll("grade" + grade);   // the demo student of that grade
                classes.Add(room);
            }
        }

        // 20 sample quiz records from 2024, 2025, and 2026, created only on the first run.
        private void SeedResults()
        {
            AddSample("grade1", 1, "Easy", 3, 2024, 3, 12);
            AddSample("grade2", 2, "Easy", 4, 2024, 4, 18);
            AddSample("grade3", 3, "Average", 3, 2024, 6, 5);
            AddSample("grade4", 4, "Average", 2, 2024, 8, 21);
            AddSample("grade5", 5, "Difficult", 2, 2024, 9, 10);
            AddSample("grade6", 6, "Difficult", 3, 2024, 11, 14);
            AddSample("grade1", 1, "Average", 3, 2024, 12, 2);

            AddSample("grade1", 1, "Easy", 4, 2025, 2, 6);
            AddSample("grade2", 2, "Average", 3, 2025, 3, 19);
            AddSample("grade3", 3, "Easy", 5, 2025, 5, 8);
            AddSample("grade4", 4, "Average", 4, 2025, 7, 16);
            AddSample("grade5", 5, "Average", 3, 2025, 9, 3);
            AddSample("grade6", 6, "Difficult", 4, 2025, 10, 22);
            AddSample("grade2", 2, "Difficult", 3, 2025, 12, 9);

            AddSample("grade1", 1, "Easy", 5, 2026, 1, 15);
            AddSample("grade3", 3, "Average", 4, 2026, 2, 24);
            AddSample("grade4", 4, "Difficult", 3, 2026, 4, 7);
            AddSample("grade5", 5, "Easy", 5, 2026, 6, 11);
            AddSample("grade6", 6, "Average", 4, 2026, 8, 19);
            AddSample("grade2", 2, "Easy", 5, 2026, 9, 30);
        }

        private void AddSample(string username, int grade, string level, int score,
            int year, int month, int day)
        {
            results.Add(new QuizResult(username, grade, level, score, 5,
                new DateTime(year, month, day, 9, 30, 0)));
        }

        private void LoadLearningModules()
        {
            AddModuleIfNew(new LearningModule(1, "Personal Information", "Keep Private Details Safe",
                "Personal information includes your name, home address, school, and phone number.",
                "Do not share private details with strangers. Ask a trusted adult for help."));
            AddModuleIfNew(new LearningModule(1, "Kindness Online", "Be Kind on the Internet",
                "Words in games and messages can affect other people.",
                "Use kind words and tell a trusted adult if someone is unkind or frightening."));
            AddModuleIfNew(new LearningModule(2, "Passwords", "Protect Your Password",
                "A password helps protect an account and should not be shared with friends or strangers.",
                "Keep your password private and ask a trusted adult if you need help."));
            AddModuleIfNew(new LearningModule(2, "Suspicious Links", "Stop Before You Click",
                "A message from an unknown person may contain a link to an unsafe website.",
                "Do not click it. Ask a trusted adult to check the message."));
            AddModuleIfNew(new LearningModule(3, "Cyberbullying", "Respond Safely to Hurtful Messages",
                "Cyberbullying is repeated hurtful behavior through messages, games, or websites.",
                "Do not retaliate. Keep evidence and tell a trusted adult."));
            AddModuleIfNew(new LearningModule(3, "Fake Profiles", "Be Careful with Unknown Accounts",
                "Some accounts pretend to be another person to gain trust or private information.",
                "Do not send private information or photos. Check with a trusted adult."));
            AddModuleIfNew(new LearningModule(4, "Phishing", "Recognize Fake Messages",
                "Phishing messages pretend to come from a trusted service to steal account details.",
                "Do not use the message link. Visit the official service with adult guidance."));
            AddModuleIfNew(new LearningModule(4, "Unsafe Downloads", "Download Carefully",
                "Unknown files and apps may contain harmful software or unwanted programs.",
                "Use trusted sources and ask a trusted adult before downloading."));
            AddModuleIfNew(new LearningModule(5, "Online Shopping", "Check Before Buying",
                "Fake online shops may take payment without delivering the product.",
                "Check seller information and use a trusted platform with adult guidance."));
            AddModuleIfNew(new LearningModule(5, "Privacy", "Think Before You Share",
                "Photos, location details, and personal information can spread beyond the intended audience.",
                "Use privacy settings and avoid posting sensitive information."));
            AddModuleIfNew(new LearningModule(6, "OTP Scams", "Keep Verification Codes Private",
                "A one-time password or verification code is meant only for the account owner.",
                "Never give an OTP to another person, even if a message sounds urgent."));
            AddModuleIfNew(new LearningModule(6, "Misleading Offers", "Question Offers That Sound Too Good",
                "Scammers may promise prizes, jobs, or large profits to pressure people into paying.",
                "Do not pay to claim an unexpected prize. Discuss the offer with a trusted adult."));
            AddModuleIfNew(new LearningModule(1, "Online Strangers", "Talk Only to People You Know",
                "A stranger online is someone you do not know in real life. Strangers may not be who they say they are.",
                "Do not chat with strangers. Tell a trusted adult if a stranger messages you."));
            AddModuleIfNew(new LearningModule(2, "Pop-ups and Viruses", "Close Scary Pop-ups",
                "Some pop-ups say your device has a virus to trick you into clicking them.",
                "Do not click it. Close it and tell a trusted adult."));
            AddModuleIfNew(new LearningModule(3, "Online Game Safety", "Trade Safely in Games",
                "Some players trick others into giving away items, accounts, or game money.",
                "Trade only in the official game and never share your game password."));
            AddModuleIfNew(new LearningModule(4, "Strong Passwords", "Create a Strong Password",
                "A strong password is long and mixes letters, numbers, and symbols. Easy ones like 1234 are simple to guess.",
                "Use a different strong password for each account and keep it private."));
            AddModuleIfNew(new LearningModule(5, "Fake News", "Check Before You Share",
                "Fake news is false information made to look real. It spreads quickly when people share without checking.",
                "Check the source with a trusted adult before you believe or share a post."));
            AddModuleIfNew(new LearningModule(6, "Identity Theft", "Protect Your Identity",
                "Identity theft happens when someone uses your personal details, like your name or birthday, without permission.",
                "Share personal details only on trusted sites with adult guidance."));
            AddModuleIfNew(new LearningModule(6, "Public Wi-Fi", "Be Careful on Free Wi-Fi",
                "Public Wi-Fi may not be secure, and others may be able to see what you do on it.",
                "Avoid logging in to important accounts on public Wi-Fi."));
            AddModuleIfNew(new LearningModule(4, "Malware and Viruses", "Recognize Harmful Software",
                "Malware is harmful software. A computer virus is one type of malware that can affect files or how a device works.",
                "Do not open unknown downloads. Use trusted sources and ask a trusted adult for help."));
            AddModuleIfNew(new LearningModule(5, "Account Security", "Protect Your Online Accounts",
                "An account may be taken over when another person gets its password or verification code.",
                "Use a strong, private password, keep OTPs secret, and report unexpected login alerts."));
            AddModuleIfNew(new LearningModule(6, "Ransomware and Spyware", "Know About Harmful Programs",
                "Ransomware can lock files and demand payment. Spyware can collect information without permission.",
                "Do not install unfamiliar programs. Tell a trusted adult if a device behaves strangely."));
        }

        private void LoadThreatExamples()
        {
            examples.Add(new ThreatExample("Phishing",
                "\"Your account will be blocked. Click this link and enter your password now.\"",
                "Urgent language and a request for a password through a link.",
                "Do not click the link or enter your password. Tell a trusted adult."));
            examples.Add(new ThreatExample("Fake Online Shop",
                "\"Pay through this personal account to get a special discount. No cash on delivery.\"",
                "Pressure to pay quickly and unusual payment instructions.",
                "Check the seller and ask a trusted adult before paying."));
            examples.Add(new ThreatExample("Fake Job or Prize Offer",
                "\"You are selected. Pay a registration fee before receiving your reward.\"",
                "A request for money before a promised job or prize.",
                "Do not pay. Ask a trusted adult to check whether the offer is real."));
            examples.Add(new ThreatExample("Fake Profile",
                "\"Hi, I am your classmate using a new account. Send me your private details.\"",
                "An unfamiliar account asks for personal information.",
                "Verify through a trusted channel and do not share private details."));
            examples.Add(new ThreatExample("Cyberbullying",
                "\"Everyone should laugh at this person. Keep sending these hurtful messages.\"",
                "Messages intended to embarrass, threaten, or repeatedly hurt someone.",
                "Do not join in. Save the messages and tell a trusted adult."));
            examples.Add(new ThreatExample("Unsafe Download",
                "\"Download this unknown file to get a free game.\"",
                "A file or app comes from an unfamiliar website or sender.",
                "Do not download it. Ask a trusted adult first."));
            examples.Add(new ThreatExample("OTP Scam",
                "\"Send us the code you just received so we can protect your account.\"",
                "Someone asks for a one-time password or verification code.",
                "Never share the code. Contact the service through its official channel."));
            examples.Add(new ThreatExample("Privacy Risk",
                "\"Post your address and live location so your new online friends can visit.\"",
                "A request to publish private details or location.",
                "Do not post it. Tell a trusted adult."));
            examples.Add(new ThreatExample("Malware Pop-up",
                "\"Your device has a virus! Click here to clean it now.\"",
                "A scary pop-up that pushes you to click or install something.",
                "Close the pop-up, do not click it, and tell a trusted adult."));
            examples.Add(new ThreatExample("Online Stranger",
                "\"Let us chat in another app and keep it our secret.\"",
                "An unknown person asks to move to a private chat and keep secrets.",
                "Do not reply, leave the chat, and tell a trusted adult right away."));
            examples.Add(new ThreatExample("In-Game Scam",
                "\"Give me your rare item first, then I will give you two.\"",
                "A promise of more items if you give yours first.",
                "Trade only through the official game and ask a trusted adult."));
            examples.Add(new ThreatExample("Identity Theft",
                "\"Enter your full name, birthday, and ID number to claim a free gift.\"",
                "Asking for many personal details in exchange for a free reward.",
                "Do not fill it in. Ask a trusted adult to check the website."));
            examples.Add(new ThreatExample("Fake News",
                "\"Shocking! Your school will close tomorrow. Share this now!\"",
                "No trusted source and pressure to share quickly.",
                "Check with a trusted adult or an official source before sharing."));
            examples.Add(new ThreatExample("Public Wi-Fi",
                "\"Free Wi-Fi: log in to your social media account to connect.\"",
                "A free network asks for your account password.",
                "Do not log in to important accounts on public Wi-Fi."));
            examples.Add(new ThreatExample("Weak Password",
                "\"Use 1234 as your password so you will never forget it.\"",
                "An easy-to-guess password that others could try.",
                "Use a long password with letters, numbers, and symbols, and keep it private."));
            examples.Add(new ThreatExample("Malware",
                "\"A free app asks you to install an extra unknown program.\"",
                "The download comes from an unfamiliar website or requests unusual permissions.",
                "Do not install it. Use trusted app sources and ask a trusted adult."));
            examples.Add(new ThreatExample("Computer Virus",
                "\"A downloaded file causes unfamiliar programs or files to appear.\"",
                "The device behaves unusually after opening an unknown file.",
                "Stop opening the file and ask a trusted adult to run a trusted security check."));
            examples.Add(new ThreatExample("Ransomware",
                "\"A message says your files are locked and asks for money to restore them.\"",
                "A program suddenly prevents access to files and demands payment.",
                "Do not pay or respond on your own. Tell a trusted adult and seek trusted technical help."));
            examples.Add(new ThreatExample("Spyware",
                "\"An unknown app asks for permission to access information it does not need.\"",
                "An unfamiliar app requests excessive access to device information.",
                "Do not grant unnecessary permissions. Ask a trusted adult to review the app."));
            examples.Add(new ThreatExample("Account Takeover",
                "\"You receive a sign-in alert for an account you did not access.\"",
                "Unexpected login alerts or changes to account settings.",
                "Tell a trusted adult and use the service's official account recovery process."));
            examples.Add(new ThreatExample("Impersonation Scam",
                "\"A message pretends to be from a school official and asks for account details.\"",
                "The sender uses an unfamiliar account and asks for confidential information.",
                "Verify the request through the school's official contact channel."));
            examples.Add(new ThreatExample("QR Code Scam",
                "\"A poster asks you to scan a code and enter your account password.\"",
                "The code leads to an unfamiliar website requesting private details.",
                "Do not enter information. Check the destination with a trusted adult."));
        }

        // Every grade has 3 levels (Easy, Average, Difficult) with 5 questions each.
        private void LoadQuestions()
        {
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Easy", "Personal Information",
                "A stranger asks for your home address. What should you do?",
                "Share it", "Keep it private and tell a trusted adult", "Post it online", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Easy", "Kindness Online",
                "Someone is unkind to you in a game. What should you do?",
                "Be unkind back", "Share your password", "Tell a trusted adult", 'C'));

            AddQuestionIfNew(new CyberSafetyQuestion(2, "Easy", "Password Safety",
                "What should you do with your password?",
                "Keep it private", "Tell everyone", "Post it online", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Average", "Suspicious Links",
                "An unknown person sends a link to win a toy. What is safest?",
                "Click quickly", "Ask a trusted adult first", "Send your details", 'B'));

            AddQuestionIfNew(new CyberSafetyQuestion(3, "Easy", "Cyberbullying",
                "Someone repeatedly sends hurtful messages. What should you do?",
                "Tell a trusted adult", "Send hurtful messages back", "Keep it secret", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Average", "Fake Profiles",
                "An unknown account asks for private photos. What should you do?",
                "Send the photos", "Ask for their password", "Do not send them and tell an adult", 'C'));

            AddQuestionIfNew(new CyberSafetyQuestion(4, "Easy", "Phishing",
                "A message asks you to enter your password through a link or your account will close. What may it be?",
                "A safe reward", "A phishing attempt", "A class activity", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Easy", "Unsafe Downloads",
                "An unknown website offers a free game file. What should you do?",
                "Download it immediately", "Share it", "Avoid it and ask a trusted adult", 'C'));

            AddQuestionIfNew(new CyberSafetyQuestion(5, "Average", "Online Shopping Scam",
                "A seller asks for payment to a personal account and gives no shop details. What should you do?",
                "Pay immediately", "Check with a trusted adult and verify the seller", "Send more money", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Easy", "Privacy",
                "Which information should you avoid sharing publicly?",
                "Favorite color", "Favorite cartoon", "Home address and phone number", 'C'));

            AddQuestionIfNew(new CyberSafetyQuestion(6, "Easy", "OTP Scam",
                "A message asks for your OTP to stop your account from being blocked. What should you do?",
                "Share the OTP", "Post the OTP online", "Never share it", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Easy", "Misleading Offers",
                "An online message promises a prize if you pay a fee first. What is the warning sign?",
                "It asks for money before giving the prize", "It gives clear details", "A trusted adult checks it", 'A'));

            AddQuestionIfNew(new CyberSafetyQuestion(1, "Average", "Online Strangers",
                "Someone you do not know sends you a message. What should you do?",
                "Tell a trusted adult and do not reply", "Reply with your name", "Send your photo", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Average", "Password Safety",
                "Who can know your password?",
                "Anyone who asks", "Only you and a trusted adult", "All your online friends", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Easy", "Kindness Online",
                "Which message is kind?",
                "You are so slow!", "Nobody likes you.", "Nice try, let us play again!", 'C'));

            AddQuestionIfNew(new CyberSafetyQuestion(2, "Average", "Pop-ups and Viruses",
                "A pop-up says your tablet has a virus and tells you to click it. What should you do?",
                "Click it quickly", "Download what it offers", "Close it and tell a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Easy", "Personal Information",
                "Which can you safely share with a stranger online?",
                "Your home address", "Your school name", "None of your private details", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Easy", "Suspicious Links",
                "A stranger sends a link to a free game. What should you do?",
                "Do not click it and ask a trusted adult", "Click it", "Forward it to your friends", 'A'));

            AddQuestionIfNew(new CyberSafetyQuestion(3, "Average", "Online Game Safety",
                "A player says: Give me your rare item first and I will give you two. What is this?",
                "A fair trade", "A possible game scam", "A free gift", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Average", "Online Strangers",
                "A stranger in a game asks you to chat in a private app and keep it secret. What should you do?",
                "Agree and keep the secret", "Give your phone number", "Stop chatting and tell a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Easy", "Password Safety",
                "A friend asks for your game password to help you level up. What should you do?",
                "Say no and keep it private", "Share it", "Post it in the chat", 'A'));

            AddQuestionIfNew(new CyberSafetyQuestion(4, "Easy", "Strong Passwords",
                "Which password is the strongest?",
                "1234", "myname", "Bl!ue7Tree#42", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Average", "Malware",
                "What can happen when you download an unknown file?",
                "It may put harmful software on your device", "Your device becomes faster", "Nothing can happen", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Average", "Identity Theft",
                "A website asks for your full name, birthday, and ID to give a free gift. What should you do?",
                "Fill in everything", "Ask a trusted adult to check it first", "Share it with friends", 'B'));

            AddQuestionIfNew(new CyberSafetyQuestion(5, "Average", "Fake News",
                "A post with no source says school will close tomorrow. What should you do before sharing it?",
                "Share it right away", "Check a trusted source with an adult", "Add more details to it", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Easy", "Phishing",
                "An email says you won a prize and asks you to log in through a link. What may it be?",
                "A phishing attempt", "A real prize", "A school message", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Average", "Online Shopping Scam",
                "A shop has very low prices but no contact details and no returns. What should you do?",
                "Buy right away", "Pay with a friend's account", "Avoid it and check with a trusted adult", 'C'));

            AddQuestionIfNew(new CyberSafetyQuestion(6, "Easy", "Identity Theft",
                "What is identity theft?",
                "Using someone's personal details without permission", "Forgetting your password", "Changing your username", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Average", "Public Wi-Fi",
                "What is safest on free public Wi-Fi?",
                "Log in to your bank or email", "Avoid logging in to important accounts", "Share your password with the shop", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Average", "Fake News",
                "Which is a sign of fake news?",
                "It names a trusted source", "It has clear and checked facts", "It is shocking and has no source", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Easy", "Malware and Viruses",
                "What is malware?",
                "A type of harmful software", "A safe school website", "A computer accessory", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Difficult", "Account Security",
                "You receive an alert about a login you did not make. What should you do?",
                "Ignore it", "Tell a trusted adult and check the account through its official service", "Share your OTP with the sender", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Difficult", "Ransomware",
                "A program locks files and demands money. What should you do?",
                "Pay immediately by yourself", "Download another unknown program", "Tell a trusted adult and seek trusted technical help", 'C'));

            // ----- Grade 1 (more questions so every level has 5) -----
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Easy", "Online Safety",
                "When you see something scary online, who should you tell?",
                "A trusted adult", "Nobody", "A stranger", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Easy", "Kindness Online",
                "Which is a good way to talk online?",
                "Tease others", "Use kind words", "Use mean words", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Average", "Online Strangers",
                "A stranger online says they are a kid like you and wants your photo. What should you do?",
                "Send it", "Send it if they send theirs first", "Do not send it and tell a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Average", "Suspicious Links",
                "A pop-up says you won a free tablet. What should you do?",
                "Close it and tell a trusted adult", "Click it", "Type your name in", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Average", "Personal Information",
                "Which information is private and should not be shared online?",
                "Your favorite food", "Your home address", "Your favorite color", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Difficult", "Personal Information",
                "A friend you only know online asks where you live and which school you go to. What is the safest choice?",
                "Tell them, because they are a friend", "Share only the school name", "Do not share it and tell a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Difficult", "Password Safety",
                "An online player says: I am a game helper, tell me your password to get free gems. What should you do?",
                "Never share it and tell a trusted adult", "Give the password", "Share half of it", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Difficult", "Online Strangers",
                "A message says: Do not tell your parents about our chat. What does this tell you?",
                "It is a good secret", "It is a warning sign, so tell a trusted adult", "It is a game rule", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Difficult", "Kindness Online",
                "Someone keeps sending you mean messages in a game chat. Which action is best?",
                "Reply with mean messages", "Ignore it and never tell anyone", "Do not reply, save the messages, and tell a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(1, "Difficult", "Personal Information",
                "A website asks for your full name, address, and phone number to play a free game. What should you do?",
                "Fill it in", "Leave the website and ask a trusted adult", "Fill in only your phone number", 'B'));

            // ----- Grade 2 (more questions so every level has 5) -----
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Easy", "Password Safety",
                "Which of these is a safe password habit?",
                "Write it on your profile", "Share it with classmates", "Keep it secret", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Easy", "Online Safety",
                "Who should you ask for help if something online feels wrong?",
                "A trusted adult", "A stranger", "Nobody", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Average", "Online Strangers",
                "An online friend asks you to keep a chat secret from your family. What should you do?",
                "Keep the secret", "Tell a trusted adult", "Ask for more secrets", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Average", "Personal Information",
                "A game asks you to enter your full name and birthday to get free coins. What should you do?",
                "Enter them", "Share them with friends", "Stop and ask a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Average", "Suspicious Links",
                "What is the safest thing to do with an unknown email attachment?",
                "Do not open it and ask a trusted adult", "Open it", "Forward it to a friend", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Difficult", "Pop-ups and Viruses",
                "A message says: Your tablet is infected! Install this app now. What is the best response?",
                "Install the app", "Close the message and tell a trusted adult", "Click Allow so it can scan", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Difficult", "Fake Profiles",
                "A classmate's account sends you a strange link, but the message does not sound like them. What should you do?",
                "Do not click it and check with your classmate in person or tell an adult", "Click it to see", "Share it with the class", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Difficult", "Password Safety",
                "Why should you not use the same password everywhere?",
                "It is easy to remember, so it is better", "If one account is stolen, the others may be stolen too", "Passwords never get stolen", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Difficult", "Misleading Offers",
                "A website says you won a prize and asks for your parent's card number. What should you do?",
                "Enter the number quickly", "Send a photo of the card", "Close it and tell a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(2, "Difficult", "Safe Browsing",
                "You see a scary video link shared in a group chat. What should you do?",
                "Do not click it and tell a trusted adult", "Click it", "Share it to warn others", 'A'));

            // ----- Grade 3 (more questions so every level has 5) -----
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Easy", "Cyberbullying",
                "What is cyberbullying?",
                "Sharing a funny video", "Playing games with friends", "Repeated hurtful behavior online", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Easy", "Personal Information",
                "Which is a safe way to use a screen name online?",
                "Use your full name and school", "Use a nickname that hides your details", "Use your phone number", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Easy", "Online Safety",
                "Who should you tell if you see something upsetting online?",
                "A trusted adult", "Nobody", "Strangers", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Average", "Online Game Safety",
                "A player offers free game money if you share your account login. What is this?",
                "A possible scam", "A generous gift", "A game rule", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Average", "Cyberbullying",
                "Which action helps when someone bullies you online?",
                "Delete everything and say nothing", "Save the evidence and tell a trusted adult", "Bully them back", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Difficult", "Fake Profiles",
                "An account with a new name says it is your cousin and asks for your address. What is the safest step?",
                "Send the address", "Give only the street name", "Confirm with your family through a trusted way first", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Difficult", "Cyberbullying",
                "A group chat keeps making fun of one classmate. What should you do?",
                "Join in so you are not the next target", "Do not join, support the classmate, and tell a trusted adult", "Stay silent and watch", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Difficult", "Online Game Safety",
                "A player asks you to download a file to unlock a free skin. Why is this risky?",
                "The file may contain harmful software", "Free skins are always real", "It makes your game faster", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Difficult", "Password Safety",
                "Why is it unsafe to use the same game password on other websites?",
                "It is always safe", "If one site is hacked, your other accounts may be at risk", "Websites share passwords with friends", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(3, "Difficult", "Online Strangers",
                "A stranger sends a friend request and knows your school's name. What should you think?",
                "They must be a friend", "They are a teacher", "They may have found information about you, so be careful and tell an adult", 'C'));

            // ----- Grade 4 (more questions so every level has 5) -----
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Easy", "Strong Passwords",
                "What makes a password stronger?",
                "Using only your name", "Using 1111", "Making it long with letters, numbers, and symbols", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Average", "Phishing",
                "How can you check if a link in a message is safe?",
                "Click it to find out", "Ask a trusted adult and visit the official site yourself", "Reply to the sender", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Average", "Account Security",
                "What is two-step verification?",
                "Logging in twice", "A code or approval needed in addition to your password", "Using two accounts", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Average", "Phishing",
                "An email from a game company has spelling mistakes and says your account will be deleted in one hour. What is likely?",
                "A normal message", "A game invitation", "A phishing attempt", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Difficult", "Phishing",
                "Which is the biggest warning sign of a fake website?",
                "The web address looks slightly different from the real one and it asks for your password", "It loads fast", "It has colorful pictures", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Difficult", "Phishing",
                "You get a text: Click here to claim your free data load, offer ends in 5 minutes. What is the best response?",
                "Click quickly", "Ignore the link and check through the official provider", "Forward it to friends", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Difficult", "Impersonation Scam",
                "A friend's account says: I lost my phone, please send me mobile load now. What should you do?",
                "Send the load", "Ask for their password", "Contact your friend another trusted way and tell an adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Difficult", "Unsafe Downloads",
                "Why should apps be downloaded only from official app stores?",
                "Official stores check apps, which lowers the risk of harmful software", "Official stores are slower", "There is no difference", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(4, "Difficult", "Account Security",
                "Which action best protects your online accounts?",
                "Use the same password everywhere", "Use different strong passwords and keep them private", "Share passwords with best friends", 'B'));

            // ----- Grade 5 (more questions so every level has 5) -----
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Easy", "Privacy",
                "What does a privacy setting do?",
                "Makes your device faster", "Deletes your friends", "Controls who can see your posts and information", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Easy", "Online Shopping Scam",
                "Which is a safe way to shop online?",
                "Use a trusted platform with adult guidance", "Pay a stranger by personal transfer", "Share your OTP", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Easy", "Fake News",
                "What is fake news?",
                "A school announcement", "False information made to look real", "Breaking news from a trusted source", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Average", "Fake News",
                "Which is a good way to check if a news story is true?",
                "See if trusted sources report the same story", "Count the likes", "Ask strangers in the comments", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Average", "Phishing",
                "A message says your parcel is held and asks you to pay a small fee through a link. What should you do?",
                "Pay quickly", "Reply with your address", "Check the courier through its official app or website", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Difficult", "Online Shopping Scam",
                "A website has a padlock icon. Does that guarantee it is safe from scams?",
                "Yes, always", "No, it only shows a protected connection and the site may still be fake", "Only on mobile phones", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Difficult", "Impersonation Scam",
                "A person claiming to be tech support calls and asks you to install a remote-access app. What should you do?",
                "Install it", "Give them your password", "Hang up and tell a trusted adult", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Difficult", "Privacy",
                "You posted a photo in your school uniform with a location tag. What is the risk?",
                "Strangers could learn where to find you", "There is no risk", "It makes the photo blurry", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(5, "Difficult", "Misleading Offers",
                "Which is a clear sign of a fake giveaway page?",
                "It has official verified contact details", "It asks you to pay a fee and give your login to claim the prize", "It never mentions a prize", 'B'));

            // ----- Grade 6 (more questions so every level has 5) -----
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Easy", "Identity Theft",
                "Which of these is personal information that should be protected?",
                "The weather today", "A public school holiday", "Your ID number and birthday", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Easy", "OTP Scam",
                "What is a one-time password (OTP) used for?",
                "To prove you are the account owner", "To share with friends", "To post online", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Average", "Ransomware and Spyware",
                "What is spyware?",
                "A game controller", "Software that secretly collects your information", "A kind of password", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Average", "Device Security",
                "Why should you update your apps and devices?",
                "Updates delete your files", "Updates are useless", "Updates fix security problems", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Average", "Misleading Offers",
                "What does a scammer often do to make you act quickly without thinking?",
                "Give you time to decide", "Create urgency or fear", "Send a long explanation", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Difficult", "OTP Scam",
                "A caller says they are from a bank and asks for your OTP to cancel a fraud payment. What is the best response?",
                "Share the OTP to stop the fraud", "Hang up and contact the bank using its official number", "Share half the OTP", 'B'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Difficult", "Misleading Offers",
                "A job post promises high pay for easy work but asks for a processing fee and a copy of your ID. What should you do?",
                "Do not pay or send the ID, and talk to a trusted adult", "Pay the fee only", "Send only the ID", 'A'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Difficult", "Phishing",
                "Which term describes phishing that targets one specific person using details about them?",
                "Random spam", "A system update", "Spear phishing", 'C'));
            AddQuestionIfNew(new CyberSafetyQuestion(6, "Difficult", "Account Security",
                "Your friend's social media account suddenly posts strange investment links. What is the most likely cause?",
                "The friend is a financial expert", "The account may have been hacked", "The app is broken", 'B'));
        }
        // Green = success, red = error or warning, yellow = information.
        private void Message(string message)
        {
            string text = message.ToLower();
            ConsoleColor color = ConsoleColor.Yellow;
            if (text.Contains("successfully") || text.Contains("report saved"))
                color = ConsoleColor.Green;
            else if (text.Contains("invalid") || text.Contains("cannot") ||
                     text.Contains("already") || text.Contains("required") ||
                     text.Contains("could not") || text.Contains("must be") ||
                     text.Contains("please enter"))
                color = ConsoleColor.Red;

            Console.WriteLine();
            PrintColor(message, color);
            Pause();
        }

        private void Pause()
        {
            PrintColor("\nPress Enter to continue.", ConsoleColor.DarkGray);
            Console.ReadLine();
        }

        // Prints one line in the chosen color, then restores the default color.
        private void PrintColor(string text, ConsoleColor color)
        {
            ConsoleStyle.Set(color);
            Console.WriteLine(text);
            ConsoleStyle.Reset();
        }

        // Prints a screen title inside a box made of straight lines.
        private void Title(string text)
        {
            ConsoleStyle.Set(ConsoleColor.Yellow);
            string t = text.Trim('=', ' ');
            Console.WriteLine();
            Console.WriteLine("┌" + new string('─', t.Length + 2) + "┐");
            Console.WriteLine("│ " + t + " │");
            Console.WriteLine("└" + new string('─', t.Length + 2) + "┘");
            ConsoleStyle.Reset();
        }
    }

    public class Program
    {
        public static void Main(string[] args)
        {
            // Sets the terminal encoding for readable table borders and chart bars.
            try { Console.OutputEncoding = Encoding.UTF8; }
            catch (IOException) { }

            OnlineScamAwarenessSystem system = new OnlineScamAwarenessSystem();
            system.Run();
        }
    }
}
