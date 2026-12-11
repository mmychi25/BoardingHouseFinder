using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Spectre.Console;

namespace BoardingHouseFinder2
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Database db = new Database();
            db.Initialize();
            db.RemindDueBills();
            db.IssueMissingReservationFees();
            db.CheckInPaidReservations();
            Ui.BeforeMenu = db.AutoSave;

            int choice = 0;

            try
            {
                while (choice != 6 && !db.StopWithoutSaving)
                {
                    Ui.Banner();
                    choice = Ui.Choose(new string[] { "Sign In", "Register as Renter", "Register as Landlord",
                                                      "Quick Search (No Sign In)", "Announcements, Rules and FAQs",
                                                      "Exit and Save Files" });
                    try
                    {
                        if (choice == 1)
                        {
                            UserAccount? user = SignIn(db);
                            if (user != null)
                            {
                                RunAccount(db, user);
                            }
                        }
                        else if (choice == 2 || choice == 3)
                        {
                            try
                            {
                                bool created = choice == 2 ? Registration.RegisterRenter(db) : Registration.RegisterLandlord(db);
                                if (created)
                                {
                                    Registration.WaitBeforeLeaving("Back to Main Menu");
                                }
                            }
                            catch (InputCancelledException)
                            {
                            }
                            finally
                            {
                                InputHelper.ClearScreen();
                            }
                        }
                        else if (choice == 4)
                        {
                            GuestMenu guest = new GuestMenu(db);
                            try
                            {
                                guest.Run();
                            }
                            finally
                            {
                                InputHelper.ClearScreen();
                            }
                        }
                        else if (choice == 5)
                        {
                            GuestMenu guest = new GuestMenu(db);
                            try
                            {
                                guest.ShowAnnouncements();
                                AnsiConsole.WriteLine();
                                Ui.Select(null, new string[] { "Back" });
                            }
                            finally
                            {
                                InputHelper.ClearScreen();
                            }
                        }
                    }
                    catch (InputCancelledException)
                    {
                        Ui.Warn("Cancelled. Back to the menu.");
                    }
                }

                if (db.StopWithoutSaving)
                {
                    Ui.Line("\nThe program is closing. Run it again to load the restored backup.");
                }
                else
                {
                    Ui.Line("\nProgram finished. Good day!");
                }
            }
            catch (InputEndedException)
            {
                Ui.Line("\nInput ended (Ctrl+Z). Saving the files before closing...");
            }
            finally
            {
                db.SaveAll();
            }
        }

        static UserAccount? SignIn(Database db)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                Ui.Title("Sign In (Try " + attempt + " of 3)");
                string username = InputHelper.ReadText("Username: ");
                string password = InputHelper.ReadText("Password: ");

                UserAccount? found = db.Accounts.Login(username, password);
                if (found == null)
                {
                    Ui.Error("Wrong username or password.");
                    continue;
                }

                if (found.Status == UserAccount.StatusPending)
                {
                    Ui.Warn("Your landlord account is still waiting for the admin's approval.");
                    return null;
                }
                if (found.Status == UserAccount.StatusRejected)
                {
                    Ui.Error("Your landlord registration was rejected. Please contact the admin.");
                    return null;
                }
                if (found.Status == UserAccount.StatusDeactivated)
                {
                    Ui.Error("This account is deactivated. Please contact the admin.");
                    return null;
                }

                return found;
            }

            Ui.Error("Sign in failed. Back to the main menu.");
            return null;
        }

        static void RunAccount(Database db, UserAccount user)
        {
            InputHelper.ClearScreen();
            Ui.Success("Welcome, {0}! You are signed in as {1}.", user.FullName, UserAccount.RoleName(user.AccountRole));
            db.Log(user.Username, "Signed in as " + UserAccount.RoleName(user.AccountRole));

            Menu menu;
            if (user.AccountRole == Role.Admin)
            {
                menu = new AdminMenu(db, user);
            }
            else if (user.AccountRole == Role.Landlord)
            {
                menu = new LandlordMenu(db, user);
            }
            else if (user.AccountRole == Role.Caretaker)
            {
                menu = new CaretakerMenu(db, user);
            }
            else
            {
                menu = new RenterMenu(db, user);
            }

            menu.Run();
            db.SaveAll();

            InputHelper.ClearScreen();
        }
    }

    enum Role
    {
        Admin = 1,
        Landlord = 2,
        Caretaker = 3,
        Renter = 4
    }

    class InputEndedException : Exception
    {
    }

    class InputCancelledException : Exception
    {
    }

    interface IRecord
    {
        int Id { get; }
        string ToLine();
    }

    static class Registration
    {
        public static string AskNewUsername(Database db)
        {
            while (true)
            {
                string username = InputHelper.ReadText("New Username (0 to keep your current one): ");
                if (username == "0")
                {
                    return "";
                }
                if (username.Contains("|") || username.Contains(" "))
                {
                    Ui.Error("A username cannot have spaces or the | character.");
                    continue;
                }
                if (db.Accounts.FindByUsername(username) != null)
                {
                    Ui.Error("That username is already taken. Try another one.");
                    continue;
                }
                return username;
            }
        }

        public static string GenerateUsername(Database db, Role role)
        {
            string prefix = UserAccount.RoleName(role).ToLower();
            int highest = 0;
            foreach (UserAccount u in db.Accounts.GetAll())
            {
                string name = u.Username.ToLower();
                int number;
                if (name.StartsWith(prefix) && int.TryParse(name.Substring(prefix.Length), NumberStyles.None,
                                                             CultureInfo.InvariantCulture, out number) && number > highest)
                {
                    highest = number;
                }
            }

            int next = highest + 1;
            while (db.Accounts.FindByUsername(prefix + next) != null)
            {
                next = next + 1;
            }
            return prefix + next;
        }

        public static void WaitBeforeLeaving(string label)
        {
            AnsiConsole.WriteLine();
            Ui.Note("Remember your username before you continue.");
            Ui.Select(null, new string[] { label });
        }

        public static string AskNewPassword()
        {
            while (true)
            {
                string password = InputHelper.ReadText("Password (at least 6 characters): ");
                if (password.Contains("|"))
                {
                    Ui.Error("The character | cannot be used in a password.");
                    continue;
                }
                if (password.Length < 6)
                {
                    Ui.Error("The password is too short.");
                    continue;
                }

                string again = InputHelper.ReadText("Confirm Password: ");
                if (again != password)
                {
                    Ui.Error("The passwords do not match. Try again.");
                    continue;
                }
                return password;
            }
        }

        public static UserAccount? CreateAccount(Database db, Role role, string status, int employerId, bool canRecordPayments)
        {
            Ui.Title("Register " + UserAccount.RoleName(role) + " Account");
            string fullName = InputHelper.ReadText("Full Name: ");
            string gender = InputHelper.ChooseFrom("Gender", UserAccount.Genders);
            string contact = InputHelper.ReadText("Contact Number: ");

            string occupation = "";
            string emergency = "";
            if (role == Role.Renter)
            {
                occupation = AskOccupation();
                emergency = InputHelper.ReadText("Emergency Contact (name and number): ");
            }

            string password = AskNewPassword();
            string username = GenerateUsername(db, role);

            UserAccount account = db.Accounts.Add(username, password, fullName, role, gender, contact, occupation,
                                                  emergency, status, employerId, canRecordPayments);
            AnsiConsole.MarkupLine("[bold " + Theme.Good + "]Username: " + Markup.Escape(username) + "[/]");
            Ui.Note("This username was made for you. You can change it anytime in My Profile > Change Username.");
            return account;
        }

        public static string AskOccupation()
        {
            string kind = InputHelper.ChooseFrom("You are a", new string[] { "Student", "Worker" });
            string where;
            if (kind == "Student")
            {
                where = InputHelper.ReadText("School (CIT, UC, UV, etc.): ");
            }
            else
            {
                where = InputHelper.ReadText("Workplace: ");
            }
            return kind + " - " + where;
        }

        public static bool RegisterRenter(Database db)
        {
            UserAccount? u = CreateAccount(db, Role.Renter, UserAccount.StatusActive, 0, false);
            if (u == null)
            {
                return false;
            }

            db.Log(u.Username, "Registered as renter");
            db.Notify(u.Id, "Welcome! Use Search Boarding Houses to find a room, then send a reservation request.");
            Ui.Success("Account created! Sign in with the username {0} and the password you chose.", u.Username);
            return true;
        }

        public static bool RegisterLandlord(Database db)
        {
            UserAccount? u = CreateAccount(db, Role.Landlord, UserAccount.StatusPending, 0, false);
            if (u == null)
            {
                return false;
            }

            db.Log(u.Username, "Registered as landlord (waiting for verification)");
            db.NotifyRole(Role.Admin, "New landlord registration: " + u.FullName + " (" + u.Username + ") is waiting for verification.");
            Ui.Success("Registration sent! An admin must approve your account before you can sign in as {0}.", u.Username);
            return true;
        }
    }
}
