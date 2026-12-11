using System;
using System.Collections;
using System.Globalization;
using System.IO;

namespace BoardingHouseFinder2
{
    class AdminMenu : Menu
    {
        private static readonly string BackupFolder = Path.Combine(FileHandler.AppFolder, "backups");

        public AdminMenu(Database db, UserAccount user) : base(db, user)
        {
        }

        protected override bool CanHandle(BoardingHouse h)
        {
            return true;
        }

        public override void Run()
        {
            int choice = 0;
            while (choice != 12 && !Stopping)
            {
                Ui.Title("Admin Menu");
                ShowUnreadLine();
                Ui.Line("Waiting for verification: {0} landlord(s), {1} listing(s)", PendingLandlords().Count,
                        db.Houses.WithVerification(BoardingHouse.VerifyPending).Count);
                choice = Ui.Choose(new string[] { "Dashboard", "User Management", "Landlord Verification",
                                                  "Boarding House Verification", "Content Management", "Review Moderation",
                                                  "Reports and Logs", "Backup and Restore", "Notifications", "My Profile",
                                                  "My Recent Activity", "Log out" });
                try
                {
                    if (choice == 1)
                    {
                        RecordActivity("Dashboard");
                        ShowAdminDashboard();
                    }
                    else if (choice == 2)
                    {
                        RecordActivity("User Management");
                        UserManagement();
                    }
                    else if (choice == 3)
                    {
                        RecordActivity("Landlord Verification");
                        LandlordVerification();
                    }
                    else if (choice == 4)
                    {
                        RecordActivity("Boarding House Verification");
                        HouseVerification();
                    }
                    else if (choice == 5)
                    {
                        RecordActivity("Content Management");
                        ContentManagement();
                    }
                    else if (choice == 6)
                    {
                        RecordActivity("Review Moderation");
                        ReviewModeration();
                    }
                    else if (choice == 7)
                    {
                        RecordActivity("Reports and Logs");
                        ReportsAndLogs();
                    }
                    else if (choice == 8)
                    {
                        RecordActivity("Backup and Restore");
                        BackupAndRestore();
                    }
                    else if (choice == 9)
                    {
                        ShowNotifications();
                    }
                    else if (choice == 10)
                    {
                        ManageProfile();
                    }
                    else if (choice == 11)
                    {
                        ShowMyActivity();
                    }
                    else if (choice == 12)
                    {
                        RecordActivity("Signed out");
                        InputHelper.ClearScreen();
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private ArrayList PendingLandlords()
        {
            ArrayList list = new ArrayList();
            foreach (UserAccount u in db.Accounts.WithRole(Role.Landlord))
            {
                if (u.Status == UserAccount.StatusPending)
                {
                    list.Add(u);
                }
            }
            return list;
        }

        private ArrayList SummaryPairs()
        {
            ArrayList all = db.Accounts.GetAll();
            int active = 0;
            int deactivated = 0;
            foreach (UserAccount u in all)
            {
                if (u.Status == UserAccount.StatusActive)
                {
                    active = active + 1;
                }
                else if (u.Status == UserAccount.StatusDeactivated)
                {
                    deactivated = deactivated + 1;
                }
            }

            int slots = 0;
            int used = 0;
            foreach (Room r in db.Rooms.GetAll())
            {
                slots = slots + r.Capacity;
                used = used + db.TenantCount(r);
            }

            double revenue = 0;
            double thisYear = 0;
            double thisMonth = 0;
            DateTime now = DateTime.Now;
            foreach (Payment p in db.Payments.GetAll())
            {
                revenue = revenue + p.Amount;
                if (p.Year == now.Year)
                {
                    thisYear = thisYear + p.Amount;
                    if (p.Month == now.Month)
                    {
                        thisMonth = thisMonth + p.Amount;
                    }
                }
            }

            int openComplaints = 0;
            foreach (Complaint c in db.Complaints.GetAll())
            {
                if (c.IsOpen)
                {
                    openComplaints = openComplaints + 1;
                }
            }

            ArrayList pairs = new ArrayList();
            pairs.Add(Ui.Pair("Total Users", all.Count + " (" + active + " active, " + deactivated + " deactivated)"));
            pairs.Add(Ui.Pair("Landlords", Num(db.Accounts.WithRole(Role.Landlord).Count)));
            pairs.Add(Ui.Pair("Caretakers", Num(db.Accounts.WithRole(Role.Caretaker).Count)));
            pairs.Add(Ui.Pair("Renters", Num(db.Accounts.WithRole(Role.Renter).Count)));
            pairs.Add(Ui.Pair("Total Boarding Houses", db.Houses.Count + " (" + db.Houses.Approved().Count + " approved)"));
            pairs.Add(Ui.Pair("Total Rooms", Num(db.Rooms.Count)));
            pairs.Add(Ui.Pair("Slots Occupied", used + " of " + slots + " (" + TableFormatter.Percent(used, slots) + ")"));
            pairs.Add(Ui.Pair("Total Revenue", Money(revenue)));
            pairs.Add(Ui.Pair("Revenue This Year", Money(thisYear)));
            pairs.Add(Ui.Pair("Revenue This Month", Money(thisMonth)));
            pairs.Add(Ui.Pair("Pending Verifications", PendingLandlords().Count + " landlord(s), " +
                              db.Houses.WithVerification(BoardingHouse.VerifyPending).Count + " listing(s)"));
            pairs.Add(Ui.Pair("Open Complaints", Num(openComplaints)));
            pairs.Add(Ui.Pair("Reviews Posted", Num(db.Reviews.Count)));
            return pairs;
        }

        private void ShowAdminDashboard()
        {
            Ui.Title("System Dashboard");
            Ui.ShowCard("Summary", SummaryPairs());
            Ui.ShowBarChart("Users by Role", RoleNames(), UsersPerRole(), "");
            ShowOccupancyCharts(db.Houses.GetAll());
        }

        private static string[] RoleNames()
        {
            return new string[] { "Renters", "Landlords", "Caretakers", "Admins" };
        }

        private double[] UsersPerRole()
        {
            return new double[] { db.Accounts.WithRole(Role.Renter).Count, db.Accounts.WithRole(Role.Landlord).Count,
                                  db.Accounts.WithRole(Role.Caretaker).Count, db.Accounts.WithRole(Role.Admin).Count };
        }

        private void DisplayAccounts(ArrayList list, string title)
        {
            ArrayList rows = new ArrayList();
            foreach (UserAccount u in list)
            {
                string details = "";
                if (u.AccountRole == Role.Renter && u.RoomId != 0)
                {
                    details = "Room " + db.RoomLabel(u.RoomId) + " of " + HouseNameOfRoom(u.RoomId);
                }
                else if (u.AccountRole == Role.Renter)
                {
                    details = u.Occupation;
                }
                else if (u.AccountRole == Role.Caretaker)
                {
                    details = "Works for " + db.NameOf(u.EmployerId);
                }
                else if (u.AccountRole == Role.Landlord)
                {
                    details = db.Houses.OwnedBy(u.Id).Count + " boarding house(s)";
                }

                rows.Add(new string[] { Num(u.Id), u.Username, UserAccount.RoleName(u.AccountRole), u.FullName,
                                        u.ContactNumber, details, u.Status });
            }

            Ui.ShowTable(title, new string[] { "ID", "Username", "Role", "Full Name", "Contact", "Details", "Status" }, rows);
        }

        private UserAccount? AskUser(string verb)
        {
            ArrayList others = new ArrayList();
            foreach (UserAccount u in db.Accounts.GetAll())
            {
                if (u.Id != MyId)
                {
                    others.Add(u);
                }
            }

            return Ui.Pick<UserAccount>("Choose a user to " + verb, others, UserLabel);
        }

        private static string UserLabel(UserAccount u)
        {
            return u.FullName + "  (" + u.Username + ")  ·  " + UserAccount.RoleName(u.AccountRole) + "  ·  " + u.Status;
        }

        private void UserManagement()
        {
            int choice = 0;
            while (choice != 6)
            {
                Ui.Title("User Management");
                choice = Ui.Choose(new string[] { "View All Users", "View Users by Role", "Activate User",
                                                  "Deactivate User", "Delete User", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayAccounts(db.Accounts.GetAll(), "All Users");
                    }
                    else if (choice == 2)
                    {
                        string role = InputHelper.ChooseFrom("Role", new string[] { "Admin", "Landlord", "Caretaker", "Renter" });
                        Role chosen = Role.Renter;
                        if (role == "Admin")
                        {
                            chosen = Role.Admin;
                        }
                        else if (role == "Landlord")
                        {
                            chosen = Role.Landlord;
                        }
                        else if (role == "Caretaker")
                        {
                            chosen = Role.Caretaker;
                        }
                        DisplayAccounts(db.Accounts.WithRole(chosen), role + " Accounts");
                    }
                    else if (choice == 3 || choice == 4)
                    {
                        DisplayAccounts(db.Accounts.GetAll(), "All Users");
                        string verb = "activate";
                        if (choice == 4)
                        {
                            verb = "deactivate";
                        }
                        UserAccount? u = AskUser(verb);
                        if (u == null)
                        {
                            continue;
                        }

                        if (choice == 3)
                        {
                            u.Status = UserAccount.StatusActive;
                            db.Notify(u.Id, "Your account was activated by the admin.");
                        }
                        else
                        {
                            u.Status = UserAccount.StatusDeactivated;
                        }
                        RecordActivity("Set user " + u.Username + " to " + u.Status);
                        Ui.Success("{0} is now {1}.", u.Username, u.Status);
                    }
                    else if (choice == 5)
                    {
                        DisplayAccounts(db.Accounts.GetAll(), "All Users");
                        DeleteUser();
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void DeleteUser()
        {
            UserAccount? u = AskUser("delete");
            if (u == null)
            {
                return;
            }

            if (u.AccountRole == Role.Landlord && db.Houses.OwnedBy(u.Id).Count > 0)
            {
                Ui.Error("{0} still owns boarding houses. Deactivate the account instead.", u.Username);
                return;
            }
            if (u.AccountRole == Role.Renter && (u.RoomId != 0 || db.Bills.ForTenant(u.Id).Count > 0))
            {
                Ui.Error("{0} is a tenant or has bills and receipts. Deactivate the account instead.", u.Username);
                return;
            }

            if (!InputHelper.ReadYesNo("Are you sure? (y/n): "))
            {
                Ui.Line("Delete cancelled.");
                return;
            }

            if (u.AccountRole == Role.Caretaker)
            {
                foreach (BoardingHouse h in db.Houses.CaredBy(u.Id))
                {
                    h.CaretakerId = 0;
                    db.Notify(h.OwnerId, "Caretaker " + u.FullName + " was deleted, so " + h.Name + " has no caretaker now.");
                }
            }
            if (u.AccountRole == Role.Renter)
            {
                foreach (Reservation r in db.Reservations.ForRenter(u.Id))
                {
                    if (r.IsOpen)
                    {
                        r.Status = Reservation.StatusCancelled;
                        r.Reply = "Account deleted by the admin.";
                    }
                }
            }

            db.Accounts.Remove(u);
            RecordActivity("Deleted user " + u.Username);
            Ui.Success("Account deleted.");
        }

        private void LandlordVerification()
        {
            ArrayList pending = PendingLandlords();
            if (pending.Count == 0)
            {
                Ui.Line("No landlord is waiting for verification.");
                return;
            }

            Ui.Title("Landlord Verification");
            DisplayAccounts(pending, "Landlords Waiting for Verification");
            UserAccount? u = Ui.Pick<UserAccount>("Choose a landlord to verify", pending, UserLabel);
            if (u == null)
            {
                return;
            }

            string decision = InputHelper.ChooseFrom("Decision", new string[] { "Approve", "Reject", "Decide Later" });
            if (decision == "Approve")
            {
                u.Status = UserAccount.StatusActive;
                db.Notify(u.Id, "Your landlord account was approved. You can now add your boarding houses.");
                RecordActivity("Approved landlord " + u.Username);
                Ui.Success("{0} is approved and can now sign in.", u.FullName);
            }
            else if (decision == "Reject")
            {
                string reason = InputHelper.ReadText("Reason: ");
                u.Status = UserAccount.StatusRejected;
                db.Notify(u.Id, "Your landlord registration was rejected. Reason: " + reason);
                RecordActivity("Rejected landlord " + u.Username);
                Ui.Success("{0} was rejected.", u.FullName);
            }
        }

        private void HouseVerification()
        {
            int choice = 0;
            while (choice != 5)
            {
                Ui.Title("Boarding House Verification");
                choice = Ui.Choose(new string[] { "View Pending Listings", "View All Listings", "View Boarding House Details",
                                                  "Approve / Reject a Listing", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayHouses(db.Houses.WithVerification(BoardingHouse.VerifyPending));
                    }
                    else if (choice == 2)
                    {
                        DisplayHouses(db.Houses.GetAll());
                    }
                    else if (choice == 3)
                    {
                        BoardingHouse? h = AskHouse("view", false);
                        if (h != null)
                        {
                            ShowHouseDetails(h);
                        }
                    }
                    else if (choice == 4)
                    {
                        DisplayHouses(db.Houses.GetAll());
                        BoardingHouse? h = AskHouse("verify", false);
                        if (h == null)
                        {
                            continue;
                        }

                        string decision = InputHelper.ChooseFrom("Decision", new string[] { "Approve", "Reject", "Decide Later" });
                        if (decision == "Approve")
                        {
                            h.Verification = BoardingHouse.VerifyApproved;
                            h.VerifyNote = InputHelper.ReadOptionalText("Note (optional): ");
                            db.Notify(h.OwnerId, "Your listing '" + h.Name + "' was approved and is now visible to renters.");
                            RecordActivity("Approved listing " + h.Name);
                            Ui.Success("{0} is approved.", h.Name);
                        }
                        else if (decision == "Reject")
                        {
                            h.Verification = BoardingHouse.VerifyRejected;
                            h.VerifyNote = InputHelper.ReadText("Reason (example: fake address, wrong prices): ");
                            db.Notify(h.OwnerId, "Your listing '" + h.Name + "' was rejected. Reason: " + h.VerifyNote +
                                                 ". Update it to send it back for verification.");
                            RecordActivity("Rejected listing " + h.Name);
                            Ui.Success("{0} is rejected and hidden from renters.", h.Name);
                        }
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void DisplayContent()
        {
            ArrayList rows = new ArrayList();
            foreach (ContentItem c in db.Contents.GetAll())
            {
                rows.Add(new string[] { Num(c.Id), c.Kind, c.DatePosted, c.Title, c.Body });
            }
            Ui.ShowTable("Announcements, Rules and FAQs", new string[] { "ID", "Type", "Date Posted", "Title", "Details" }, rows);
        }

        private ContentItem? AskContent(string verb)
        {
            return Ui.Pick<ContentItem>("Choose an item to " + verb, db.Contents.GetAll(),
                delegate (ContentItem c) { return c.Kind + ": " + c.Title; });
        }

        private void ContentManagement()
        {
            int choice = 0;
            while (choice != 5)
            {
                Ui.Title("Content Management");
                choice = Ui.Choose(new string[] { "Add Announcement, Rule or FAQ", "View All", "Update", "Delete", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        string kind = InputHelper.ChooseFrom("Type", ContentItem.Kinds);
                        string title = InputHelper.ReadText("Title (the question, for an FAQ): ");
                        string body = InputHelper.ReadText("Details (the answer, for an FAQ): ");
                        db.Contents.Add(kind, title, body);

                        if (kind == ContentItem.KindAnnouncement && InputHelper.ReadYesNo("Send a notification to every user? (y/n): "))
                        {
                            db.NotifyEveryone("New announcement: " + title);
                        }
                        RecordActivity("Posted " + kind + ": " + title);
                        Ui.Success("{0} posted!", kind);
                    }
                    else if (choice == 2)
                    {
                        DisplayContent();
                    }
                    else if (choice == 3)
                    {
                        DisplayContent();
                        ContentItem? c = AskContent("update");
                        if (c != null)
                        {
                            string title = InputHelper.ReadOptionalText("New Title (Enter keeps the old one): ");
                            string body = InputHelper.ReadOptionalText("New Details (Enter keeps the old one): ");
                            if (title != "")
                            {
                                c.Title = title;
                            }
                            if (body != "")
                            {
                                c.Body = body;
                            }
                            c.DatePosted = DateText.Today();
                            RecordActivity("Updated content " + c.Id);
                            Ui.Success("Updated successfully!");
                        }
                    }
                    else if (choice == 4)
                    {
                        DisplayContent();
                        ContentItem? c = AskContent("delete");
                        if (c != null)
                        {
                            if (InputHelper.ReadYesNo("Are you sure? (y/n): "))
                            {
                                db.Contents.Remove(c);
                                RecordActivity("Deleted content " + c.Id);
                                Ui.Success("Record deleted.");
                            }
                            else
                            {
                                Ui.Line("Delete cancelled.");
                            }
                        }
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void ReviewModeration()
        {
            Ui.Title("Review Moderation");
            DisplayReviews(db.Reviews.GetAll(), "All Reviews");
            Review? r = Ui.Pick<Review>("Choose a review to delete", db.Reviews.GetAll(),
                delegate (Review x) { return db.HouseName(x.HouseId) + "  ·  " + x.Rating + "/5 by " + db.NameOf(x.RenterId) +
                                             "  ·  \"" + Shorten(x.Comment, 40) + "\""; });
            if (r == null)
            {
                return;
            }

            if (!InputHelper.ReadYesNo("Are you sure? (y/n): "))
            {
                Ui.Line("Delete cancelled.");
                return;
            }

            string reason = InputHelper.ReadText("Reason (shown to the reviewer): ");
            db.Reviews.Remove(r);
            db.Notify(r.RenterId, "Your review of " + db.HouseName(r.HouseId) + " was removed by the admin. Reason: " + reason);
            RecordActivity("Deleted review " + r.Id);
            Ui.Success("Review deleted.");
        }

        private void ShowLog(string username)
        {
            ArrayList rows = new ArrayList();
            foreach (ActivityEntry e in db.Activity.Recent(username, 50))
            {
                rows.Add(new string[] { e.When, e.Username, e.What });
            }

            string title = "System Logs (Latest 50)";
            if (username != "")
            {
                title = "Activity of " + username;
            }
            Ui.ShowTable(title, new string[] { "Date and Time", "User", "Activity" }, rows);
        }

        private void ReportsAndLogs()
        {
            ReportGenerator report = new ReportGenerator(db, db.Houses.GetAll(), "All boarding houses");
            int choice = 0;
            while (choice != 7)
            {
                Ui.Title("Reports and Logs");
                choice = Ui.Choose(new string[] { "System Logs", "User Activity", "Overall System Report", "Income Report",
                                                  "Occupancy Rate Report", "Payment History", "Back" });
                try
                {
                    ReportDoc? doc = null;
                    if (choice == 1)
                    {
                        ShowLog("");
                    }
                    else if (choice == 2)
                    {
                        ShowLog(InputHelper.ReadText("Username: "));
                    }
                    else if (choice == 3)
                    {
                        doc = new ReportDoc("Overall System Report", "Whole system");
                        ArrayList rows = new ArrayList();
                        foreach (string[] pair in SummaryPairs())
                        {
                            rows.Add(pair);
                        }
                        doc.AddTable("Summary", new string[] { "Item", "Value" }, rows);
                        doc.AddChart("Users by Role", RoleNames(), UsersPerRole(), "");
                    }
                    else if (choice == 4)
                    {
                        doc = report.Income(InputHelper.ChooseYear());
                    }
                    else if (choice == 5)
                    {
                        doc = report.Occupancy();
                    }
                    else if (choice == 6)
                    {
                        doc = report.PaymentHistory(InputHelper.ChooseYearOrAll());
                    }

                    if (doc != null)
                    {
                        doc.Show();
                        doc.OfferToSave();
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private string MakeBackup(string label)
        {
            db.SaveAll();
            string folder = Path.Combine(BackupFolder, label + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(folder);

            int copied = 0;
            foreach (DataTable table in db.Tables())
            {
                if (File.Exists(table.FilePath))
                {
                    File.Copy(table.FilePath, Path.Combine(folder, table.FileName), true);
                    copied = copied + 1;
                }
            }

            Ui.Success("Backed up {0} file(s) to {1}", copied, folder);
            return folder;
        }

        private string[] ListBackups()
        {
            if (!Directory.Exists(BackupFolder))
            {
                return new string[0];
            }
            string[] folders = Directory.GetDirectories(BackupFolder);
            Array.Sort(folders);
            return folders;
        }

        private void ShowBackups(string[] folders)
        {
            ArrayList rows = new ArrayList();
            for (int i = 0; i < folders.Length; i++)
            {
                rows.Add(new string[] { Num(i + 1), Path.GetFileName(folders[i]) });
            }
            Ui.ShowTable("Backups", new string[] { "No", "Backup" }, rows);
        }

        private void BackupAndRestore()
        {
            int choice = 0;
            while (choice != 4 && !Stopping)
            {
                Ui.Title("Backup and Restore");
                choice = Ui.Choose(new string[] { "Back Up Database Now", "View Backups", "Restore a Backup", "Back" });
                try
                {
                    try
                    {
                        if (choice == 1)
                        {
                            MakeBackup("backup");
                        }
                        else if (choice == 2)
                        {
                            ShowBackups(ListBackups());
                        }
                        else if (choice == 3)
                        {
                            RestoreBackup();
                        }
                    }
                    catch (Exception error)
                    {
                        Ui.Error("Backup or restore failed: {0}", error.Message);
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void RestoreBackup()
        {
            string[] folders = ListBackups();
            if (folders.Length == 0)
            {
                Ui.Line("There are no backups to restore.");
                return;
            }

            ShowBackups(folders);
            string[] options = new string[folders.Length + 1];
            for (int i = 0; i < folders.Length; i++)
            {
                options[i] = Path.GetFileName(folders[i]);
            }
            options[folders.Length] = "Back";

            int pick = Ui.Select("Choose a backup to restore", options);
            if (pick == options.Length)
            {
                return;
            }

            Ui.Warn("Every current record will be replaced by this backup.");
            if (!InputHelper.ReadYesNo("Are you sure? (y/n): "))
            {
                Ui.Line("Restore cancelled.");
                return;
            }

            RecordActivity("Restored backup " + Path.GetFileName(folders[pick - 1]));
            MakeBackup("before_restore");

            foreach (DataTable table in db.Tables())
            {
                string source = Path.Combine(folders[pick - 1], table.FileName);
                if (File.Exists(source))
                {
                    File.Copy(source, table.FilePath, true);
                }
                else
                {
                    FileHandler.TryDelete(table.FilePath);
                }
            }

            db.StopWithoutSaving = true;
            Ui.Success("Backup restored! The program will now close. Run it again to load the restored records.");
            Ui.Note("Your records from just before the restore were saved in a 'before_restore' backup.");
        }
    }
}
