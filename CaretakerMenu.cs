using System;
using System.Collections;
using System.Globalization;

namespace BoardingHouseFinder2
{
    class CaretakerMenu : Menu
    {
        public CaretakerMenu(Database db, UserAccount user) : base(db, user)
        {
        }

        protected override bool CanHandle(BoardingHouse h)
        {
            return h.CaretakerId == MyId;
        }

        public override void Run()
        {
            int choice = 0;
            while (choice != 11)
            {
                Ui.Title("Caretaker Menu");
                Ui.Note("Works for {0}", db.NameOf(SignedInAs.EmployerId));
                ShowUnreadLine();
                if (MyHouses().Count == 0)
                {
                    Ui.Warn("No boarding house is assigned to you yet. Ask your landlord to assign one.");
                }
                choice = Ui.Choose(new string[] { "Dashboard", "Tenant Management", "Complaint Management", "Billing and Payments",
                                                  "Chat / Inquiries", "Report Maintenance Issue", "Notifications", "My Profile",
                                                  "Announcements, Rules and FAQs", "My Recent Activity", "Log out" });
                try
                {
                    if (choice == 1)
                    {
                        RecordActivity("Dashboard");
                        ShowDashboard(false);
                    }
                    else if (choice == 2)
                    {
                        RecordActivity("Tenant Management");
                        TenantManagement();
                    }
                    else if (choice == 3)
                    {
                        RecordActivity("Complaint Management");
                        ComplaintsMenu(false);
                    }
                    else if (choice == 4)
                    {
                        RecordActivity("Billing and Payments");
                        BillingMenu(false);
                    }
                    else if (choice == 5)
                    {
                        RecordActivity("Chat / Inquiries");
                        StaffInbox();
                    }
                    else if (choice == 6)
                    {
                        RecordActivity("Report Maintenance Issue");
                        MaintenanceReports();
                    }
                    else if (choice == 7)
                    {
                        ShowNotifications();
                    }
                    else if (choice == 8)
                    {
                        ManageProfile();
                    }
                    else if (choice == 9)
                    {
                        ShowAnnouncements();
                    }
                    else if (choice == 10)
                    {
                        ShowMyActivity();
                    }
                    else if (choice == 11)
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

        private void MaintenanceReports()
        {
            int choice = 0;
            while (choice != 3)
            {
                Ui.Title("Report Maintenance Issue");
                choice = Ui.Choose(new string[] { "Report an Issue to the Landlord", "Track My Reports", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayHouses(MyHouses());
                        BoardingHouse? h = AskHouse("report an issue in", true);
                        if (h == null)
                        {
                            continue;
                        }

                        int roomId = 0;
                        if (InputHelper.ReadYesNo("Is the issue inside one room? (y/n): "))
                        {
                            DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms of " + h.Name);
                            Room? r = AskRoom(h, "report");
                            if (r != null)
                            {
                                roomId = r.Id;
                            }
                        }

                        string category = InputHelper.ChooseFrom("Category", Complaint.Categories);
                        string details = InputHelper.ReadText("Describe the issue: ");
                        Complaint c = db.Complaints.Add(Complaint.KindCaretaker, MyId, h.Id, roomId, category, details);
                        db.Notify(h.OwnerId, "Caretaker " + SignedInAs.FullName + " reported a maintenance issue #" + c.Id +
                                             " (" + category + ") at " + h.Name + ".");
                        Ui.Success("Report {0} sent to the landlord on {1}. Status: {2}", c.Id, c.DateFiled, c.Status);
                    }
                    else if (choice == 2)
                    {
                        DisplayComplaints(db.Complaints.ByReporter(MyId), "My Maintenance Reports");
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }
    }
}
