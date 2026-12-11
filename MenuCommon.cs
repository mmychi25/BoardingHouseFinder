using System;
using System.Collections;
using System.Globalization;

namespace BoardingHouseFinder2
{
    abstract partial class Menu
    {
        protected Database db;
        protected UserAccount? currentUser;

        public Menu(Database db, UserAccount? currentUser)
        {
            this.db = db;
            this.currentUser = currentUser;
        }

        public abstract void Run();

        protected UserAccount SignedInAs
        {
            get
            {
                if (currentUser == null)
                {
                    throw new InvalidOperationException("Nobody is signed in.");
                }
                return currentUser;
            }
        }

        protected int MyId
        {
            get
            {
                if (currentUser == null)
                {
                    return 0;
                }
                return currentUser.Id;
            }
        }

        protected bool IsPublicView
        {
            get
            {
                return currentUser == null || currentUser.AccountRole == Role.Renter;
            }
        }

        protected bool Stopping
        {
            get
            {
                return db.StopWithoutSaving;
            }
        }

        protected static string Num(int number)
        {
            return TableFormatter.Num(number);
        }

        protected static string Money(double amount)
        {
            return TableFormatter.Money(amount);
        }

        protected static string Shorten(string text, int max)
        {
            if (text.Length <= max)
            {
                return text;
            }
            return text.Substring(0, max - 1) + "…";
        }

        protected string ReservationLabel(Reservation r)
        {
            return db.NameOf(r.RenterId) + "  ·  Room " + db.RoomLabel(r.RoomId) + ", " + HouseNameOfRoom(r.RoomId) +
                   "  ·  move-in " + r.MoveInDate + "  ·  " + r.Status;
        }

        protected void RecordActivity(string what)
        {
            if (currentUser != null)
            {
                db.Log(currentUser.Username, what);
            }
        }

        protected virtual bool CanHandle(BoardingHouse h)
        {
            return false;
        }

        protected ArrayList MyHouses()
        {
            ArrayList mine = new ArrayList();
            foreach (BoardingHouse h in db.Houses.GetAll())
            {
                if (CanHandle(h))
                {
                    mine.Add(h);
                }
            }
            return mine;
        }

        protected bool HandlesHouse(int houseId)
        {
            BoardingHouse? h = db.Houses.FindById(houseId);
            return h != null && CanHandle(h);
        }

        protected void ShowUnreadLine()
        {
            int unread = db.Notifications.UnreadCount(MyId);
            if (unread > 0)
            {
                Ui.Warn("You have {0} unread notification(s).", unread);
            }
        }

        protected void ShowNotifications()
        {
            ArrayList list = db.Notifications.ForUser(MyId);
            if (list.Count == 0)
            {
                Ui.Line("You have no notifications.");
                return;
            }

            ArrayList rows = new ArrayList();
            foreach (Notification n in list)
            {
                string status = "Read";
                if (!n.IsRead)
                {
                    status = "New";
                }
                rows.Add(new string[] { status, n.SentAt, n.Text });
            }

            Ui.ShowTable("My Notifications", new string[] { "Status", "Date and Time", "Message" }, rows);
            db.Notifications.MarkAllRead(MyId);
            Ui.Note("All notifications are now marked as read.");
        }

        public void ShowAnnouncements()
        {
            string[] kinds = ContentItem.Kinds;
            for (int i = 0; i < kinds.Length; i++)
            {
                ArrayList rows = new ArrayList();
                foreach (ContentItem c in db.Contents.OfKind(kinds[i]))
                {
                    rows.Add(new string[] { c.DatePosted, c.Title, c.Body });
                }

                string[] headers = new string[] { "Date Posted", "Title", "Details" };
                if (kinds[i] == ContentItem.KindFaq)
                {
                    headers = new string[] { "Date Posted", "Question", "Answer" };
                }
                Ui.ShowTable(ContentItem.Heading(kinds[i]), headers, rows);
            }
        }

        protected void ShowMyActivity()
        {
            ArrayList rows = new ArrayList();
            foreach (ActivityEntry e in db.Activity.Recent(SignedInAs.Username, 20))
            {
                rows.Add(new string[] { e.When, e.What });
            }

            if (rows.Count == 0)
            {
                Ui.Line("There is no activity saved for {0} yet.", SignedInAs.Username);
                return;
            }

            Ui.ShowTable("My Recent Activity (" + SignedInAs.Username + ")", new string[] { "Date and Time", "Activity" }, rows);
            Ui.Note("These lines belong to the account you signed in with. Other accounts cannot see them.");
        }

        protected void ManageProfile()
        {
            string choice = "";
            while (choice != "Back")
            {
                UserAccount me = SignedInAs;
                ArrayList info = new ArrayList();
                info.Add(Ui.Pair("Username", me.Username));
                info.Add(Ui.Pair("Role", UserAccount.RoleName(me.AccountRole)));
                info.Add(Ui.Pair("Full Name", me.FullName));
                info.Add(Ui.Pair("Gender", me.Gender));
                info.Add(Ui.Pair("Contact Number", me.ContactNumber));

                if (me.AccountRole == Role.Renter)
                {
                    info.Add(Ui.Pair("School / Workplace", me.Occupation));
                    info.Add(Ui.Pair("Emergency Contact", me.EmergencyContact));
                    if (me.IsTenant)
                    {
                        info.Add(Ui.Pair("Boarding House", HouseNameOfRoom(me.RoomId)));
                        info.Add(Ui.Pair("Room", db.RoomLabel(me.RoomId)));
                        info.Add(Ui.Pair("Checked In", me.CheckInDate));
                    }
                }
                if (me.AccountRole == Role.Caretaker)
                {
                    info.Add(Ui.Pair("Works For", db.NameOf(me.EmployerId)));
                }

                Ui.Title("My Profile");
                Ui.ShowCard("Profile", info);

                ArrayList options = new ArrayList();
                options.Add("Change Username");
                options.Add("Edit Full Name");
                options.Add("Edit Contact Number");
                options.Add("Edit Gender");
                if (me.AccountRole == Role.Renter)
                {
                    options.Add("Edit School / Workplace");
                    options.Add("Edit Emergency Contact");
                }
                options.Add("Change Password");
                options.Add("Back");

                string[] labels = (string[])options.ToArray(typeof(string));
                choice = labels[Ui.Choose(labels) - 1];
                try
                {
                    if (choice == "Change Username")
                    {
                        Ui.Note("Your current username is {0}.", me.Username);
                        string newName = Registration.AskNewUsername(db);
                        if (newName == "")
                        {
                            Ui.Line("Username not changed.");
                            continue;
                        }
                        string oldName = me.Username;
                        me.Username = newName;
                        db.Activity.RenameUser(oldName, newName);
                        Ui.Note("Sign in with {0} from now on.", newName);
                    }
                    else if (choice == "Edit Full Name")
                    {
                        me.FullName = InputHelper.ReadText("New Full Name: ");
                    }
                    else if (choice == "Edit Contact Number")
                    {
                        me.ContactNumber = InputHelper.ReadText("New Contact Number: ");
                    }
                    else if (choice == "Edit Gender")
                    {
                        me.Gender = InputHelper.ChooseFrom("Gender", UserAccount.Genders);
                    }
                    else if (choice == "Edit School / Workplace")
                    {
                        me.Occupation = Registration.AskOccupation();
                    }
                    else if (choice == "Edit Emergency Contact")
                    {
                        me.EmergencyContact = InputHelper.ReadText("New Emergency Contact (name and number): ");
                    }
                    else if (choice == "Change Password")
                    {
                        string old = InputHelper.ReadText("Current Password: ");
                        if (old != me.Password)
                        {
                            Ui.Error("Wrong password. Nothing changed.");
                            continue;
                        }
                        me.Password = Registration.AskNewPassword();
                    }

                    if (choice != "Back")
                    {
                        RecordActivity(choice);
                        Ui.Success("Profile updated successfully!");
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        protected string HouseNameOfRoom(int roomId)
        {
            BoardingHouse? h = db.HouseOfRoom(roomId);
            if (h == null)
            {
                return "-";
            }
            return h.Name;
        }

        protected BoardingHouse? AskHouse(string verb, bool mustHandle)
        {
            ArrayList choices = new ArrayList();
            foreach (BoardingHouse h in db.Houses.GetAll())
            {
                if (IsPublicView && !h.IsApproved)
                {
                    continue;
                }
                if (mustHandle && !CanHandle(h))
                {
                    continue;
                }
                choices.Add(h);
            }

            return Ui.Pick<BoardingHouse>("Choose a boarding house to " + verb, choices,
                delegate (BoardingHouse h) { return h.Name + "  (" + h.Barangay + ")"; });
        }

        protected Room? AskRoom(BoardingHouse h, string verb)
        {
            return Ui.Pick<Room>("Choose a room to " + verb, db.Rooms.OfHouse(h.Id),
                delegate (Room r) { return "Room " + r.RoomNumber + "  ·  " + r.RoomType + "  ·  " +
                                           TableFormatter.Money(r.MonthlyRent) + "/month  ·  " + db.RoomStatus(r); });
        }

        protected int FreeSlotsOfHouse(int houseId)
        {
            int free = 0;
            foreach (Room r in db.Rooms.OfHouse(houseId))
            {
                free = free + db.FreeSlots(r);
            }
            return free;
        }

        protected string RentRange(int houseId)
        {
            double low = -1;
            double high = -1;
            foreach (Room r in db.Rooms.OfHouse(houseId))
            {
                if (low < 0 || r.MonthlyRent < low)
                {
                    low = r.MonthlyRent;
                }
                if (r.MonthlyRent > high)
                {
                    high = r.MonthlyRent;
                }
            }

            if (low < 0)
            {
                return "No Rooms Yet";
            }
            if (low == high)
            {
                return Money(low);
            }
            return Money(low) + " - " + Money(high);
        }

        protected void DisplayHousesForRenters(ArrayList list)
        {
            if (list.Count == 0)
            {
                Ui.Note("No boarding house matched.");
                return;
            }

            Ui.Title("Boarding Houses and Room Prices");
            foreach (BoardingHouse h in list)
            {
                string title = h.Name + "  ·  " + h.Barangay + " (near " + h.NearbySchool + ")  ·  " + h.GenderPolicy;
                ArrayList rows = new ArrayList();
                foreach (Room r in db.Rooms.OfHouse(h.Id))
                {
                    rows.Add(new string[] { r.RoomNumber, r.RoomType, Peso(r.MonthlyRent), Peso(r.Downpayment),
                                            Peso(r.AdvanceDeposit), Peso(r.SecurityDeposit), Peso(r.MoveInTotal),
                                            Num(db.FreeSlots(r)) + "/" + Num(r.Capacity), db.RoomStatus(r) });
                }

                if (rows.Count == 0)
                {
                    Ui.Line("");
                    Ui.Line(title);
                    Ui.Note("No rooms yet.");
                    continue;
                }

                int[]? widths = null;
                if (Ui.ScreenWidth >= PriceTableWidth())
                {
                    widths = PriceWidths;
                }
                Ui.ShowTable(title, PriceHeaders, rows, false, widths);
            }
            Ui.Note("All amounts are in PHP. Move-in Total = Downpayment + Advance Deposit + Security Deposit.");
            Ui.Note(PerPersonNote);
            Ui.Note("{0} boarding house(s) found.", list.Count);
        }

        private static readonly string[] PriceHeaders = new string[] { "Room", "Type", "Rent/Month", "Downpayment",
                                                                       "Advance Deposit", "Security Deposit", "Move-in Total", "Free", "Status" };
        private static readonly int[] PriceWidths = new int[] { 5, 9, 10, 11, 15, 16, 13, 5, 17 };

        private static int PriceTableWidth()
        {
            int total = PriceWidths.Length + 1;
            foreach (int w in PriceWidths)
            {
                total = total + w + 2;
            }
            return total;
        }

        private static string Peso(double amount)
        {
            return amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        protected void DisplayHouses(ArrayList list)
        {
            ArrayList rows = new ArrayList();
            foreach (BoardingHouse h in list)
            {
                int[] slots = db.BedCount(h.Id);
                string caretaker = "None";
                if (h.CaretakerId != 0)
                {
                    caretaker = db.NameOf(h.CaretakerId);
                }

                rows.Add(new string[] { Num(h.Id), h.Name, h.Barangay, h.NearbySchool, db.NameOf(h.OwnerId), caretaker,
                                        slots[0] + "/" + slots[1], h.Verification });
            }

            Ui.ShowTable("Boarding House Listings", new string[] { "ID", "Boarding House", "Barangay", "Nearby School",
                                                                   "Owner", "Caretaker", "Slots Used", "Verification" }, rows);
        }

        protected void DisplayRooms(ArrayList list, string title)
        {
            ArrayList rows = new ArrayList();
            foreach (Room r in list)
            {
                rows.Add(new string[] { Num(r.Id), r.RoomNumber, r.RoomType, Money(r.MonthlyRent), Money(r.Downpayment),
                                        Money(r.AdvanceDeposit), Money(r.SecurityDeposit),
                                        db.TenantCount(r) + "/" + r.Capacity, db.RoomStatus(r) });
            }

            Ui.ShowTable(title, new string[] { "Room ID", "Room No", "Type", "Monthly Rent", "Downpayment",
                                               "Advance Deposit", "Security Deposit", "Slots", "Status" }, rows);
        }

        protected void DisplayReviews(ArrayList list, string title)
        {
            ArrayList rows = new ArrayList();
            foreach (Review r in list)
            {
                rows.Add(new string[] { Num(r.Id), db.HouseName(r.HouseId), r.DateWritten, db.NameOf(r.RenterId),
                                        r.Stars, r.Comment });
            }

            Ui.ShowTable(title, new string[] { "ID", "Boarding House", "Date", "Reviewed By", "Rating", "Comment" }, rows);
        }

        protected void ShowHouseDetails(BoardingHouse h)
        {
            string caretaker = "None";
            if (h.CaretakerId != 0)
            {
                caretaker = db.ContactLine(h.CaretakerId);
            }

            ArrayList info = new ArrayList();
            info.Add(Ui.Pair("House ID", Num(h.Id)));
            info.Add(Ui.Pair("Boarding House", h.Name));
            info.Add(Ui.Pair("Nearby School", h.NearbySchool));
            info.Add(Ui.Pair("Barangay", h.Barangay));
            info.Add(Ui.Pair("Street / Landmark", h.Address));
            info.Add(Ui.Pair("Gender Policy", h.GenderPolicy));
            info.Add(Ui.Pair("Amenities", h.Amenities));
            info.Add(Ui.Pair("Security Features", h.Security));
            info.Add(Ui.Pair("House Rules", h.Rules));
            info.Add(Ui.Pair("Owner", db.ContactLine(h.OwnerId)));
            info.Add(Ui.Pair("Caretaker", caretaker));
            info.Add(Ui.Pair("Rating", db.RatingText(h.Id)));
            if (!IsPublicView)
            {
                info.Add(Ui.Pair("Verification", h.Verification));
                if (h.VerifyNote != "")
                {
                    info.Add(Ui.Pair("Admin Note", h.VerifyNote));
                }
            }

            Ui.Title("Boarding House Details");
            Ui.ShowCard(h.Name, info);
            DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms and Prices");
            Ui.Note("Total to move in = Downpayment + Advance Deposit + Security Deposit.");
            Ui.Note(PerPersonNote);
            DisplayReviews(db.Reviews.ForHouse(h.Id), "Reviews");
        }

        protected const string PerPersonNote = "Prices are per person. In a Bedspace or Shared room, each renter pays the full " +
                                               "amount for their own slot; it is not split between roommates.";

        protected string PerPerson(Room r, double amount)
        {
            if (r.Capacity > 1)
            {
                return Money(amount) + " per person (" + Num(r.Capacity) + " slots)";
            }
            return Money(amount);
        }

        protected void SearchListings()
        {
            int choice = 0;
            while (choice != 12)
            {
                Ui.Title("Search Boarding Houses");
                choice = Ui.Choose(new string[] { "View All", "By Nearby School", "By Barangay", "By Price Range (Monthly Rent)",
                                                  "By Move-in Costs (Downpayment, Advance Deposit, Security Deposit)", "By Room Type",
                                                  "By Gender Policy", "By Amenities", "By Security Features","Sort by Price (Cheapest First)",
                                                  "View Boarding House Details", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayHousesForRenters(db.Houses.Approved());
                    }
                    else if (choice == 2)
                    {
                        string school = InputHelper.ReadText("Enter nearby school (CIT, UC, UV): ");
                        DisplayHousesForRenters(HousesWhere("school", school));
                    }
                    else if (choice == 3)
                    {
                        string barangay = InputHelper.ReadText("Enter barangay: ");
                        DisplayHousesForRenters(HousesWhere("barangay", barangay));
                    }
                    else if (choice == 4)
                    {
                        double min = InputHelper.ReadAmount("Minimum monthly rent: ", true);
                        double max = InputHelper.ReadAmount("Maximum monthly rent: ", true);
                        ShowMatchingRooms(Bill.TypeRent, min, max, "");
                    }
                    else if (choice == 5)
                    {
                        string fee = InputHelper.ChooseFrom("Fee", new string[] { Bill.TypeDownpayment, Bill.TypeAdvance,
                                                                                  Bill.TypeSecurity, "Total Move-in" });
                        double min = InputHelper.ReadAmount("Minimum " + fee.ToLower() + ": ", true);
                        double max = InputHelper.ReadAmount("Maximum " + fee.ToLower() + ": ", true);
                        ShowMatchingRooms(fee, min, max, "");
                    }
                    else if (choice == 6)
                    {
                        string type = InputHelper.ChooseFrom("Room Type", Room.Types);
                        ShowMatchingRooms("", 0, 0, type);
                    }
                    else if (choice == 7)
                    {
                        string policy = InputHelper.ChooseFrom("Gender Policy", BoardingHouse.GenderPolicies);
                        DisplayHousesForRenters(HousesWhere("gender", policy));
                    }
                    else if (choice == 8)
                    {
                        string amenity = InputHelper.ReadText("Enter amenity, or several with commas (WiFi, Kitchen, CR, Pets): ");
                        DisplayHousesForRenters(HousesWhere("amenities", amenity));
                    }
                    else if (choice == 9)
                    {
                        string security = InputHelper.ReadText("Enter security feature, or several with commas (CCTV, Guard, Gated): ");
                        DisplayHousesForRenters(HousesWhere("security", security));
                    }
                    else if (choice == 10)
                    {
                        DisplayHousesForRenters(SortedByPrice());
                    }
                    else if (choice == 11)
                    {
                        BoardingHouse? h = AskHouse("view", false);
                        if (h != null)
                        {
                            RecordActivity("Viewed " + h.Name);
                            ShowHouseDetails(h);
                        }
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private ArrayList HousesWhere(string field, string value)
        {
            ArrayList results = new ArrayList();
            foreach (BoardingHouse h in db.Houses.Approved())
            {
                bool match = false;
                if (field == "school")
                {
                    match = TextHelper.Has(h.NearbySchool, value);
                }
                else if (field == "barangay")
                {
                    match = TextHelper.Has(h.Barangay, value) || TextHelper.Has(h.Address, value);
                }
                else if (field == "gender")
                {
                    match = h.GenderPolicy == value;
                }
                else if (field == "amenities")
                {
                    match = TextHelper.HasEvery(h.Amenities, value);
                }
                else if (field == "security")
                {
                    match = TextHelper.HasEvery(h.Security, value);
                }

                if (match)
                {
                    results.Add(h);
                }
            }
            return results;
        }

        private ArrayList SortedByPrice()
        {
            ArrayList left = db.Houses.Approved();
            ArrayList sorted = new ArrayList();

            while (left.Count > 0)
            {
                BoardingHouse? best = null;
                double bestRent = 0;
                foreach (BoardingHouse h in left)
                {
                    double rent = LowestRent(h.Id);
                    if (best == null || rent < bestRent)
                    {
                        best = h;
                        bestRent = rent;
                    }
                }
                if (best == null)
                {
                    break;
                }
                left.Remove(best);
                sorted.Add(best);
            }
            return sorted;
        }

        private double LowestRent(int houseId)
        {
            double low = double.MaxValue;
            foreach (Room r in db.Rooms.OfHouse(houseId))
            {
                if (r.MonthlyRent < low)
                {
                    low = r.MonthlyRent;
                }
            }
            return low;
        }

        private void ShowMatchingRooms(string fee, double min, double max, string roomType)
        {
            if (min > max)
            {
                double swap = min;
                min = max;
                max = swap;
            }

            ArrayList rows = new ArrayList();
            foreach (BoardingHouse h in db.Houses.Approved())
            {
                foreach (Room r in db.Rooms.OfHouse(h.Id))
                {
                    if (roomType != "")
                    {
                        if (r.RoomType != roomType)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        double price = r.FeeFor(fee);
                        if (fee == "Total Move-in")
                        {
                            price = r.MoveInTotal;
                        }
                        if (price < min || price > max)
                        {
                            continue;
                        }
                    }

                    rows.Add(new string[] { Num(h.Id), h.Name, h.NearbySchool, r.RoomNumber, r.RoomType, Money(r.MonthlyRent),
                                            Money(r.MoveInTotal), db.TenantCount(r) + "/" + r.Capacity, db.RoomStatus(r) });
                }
            }

            Ui.ShowTable("Matching Rooms", new string[] { "House ID", "Boarding House", "Nearby School", "Room No", "Type",
                                                          "Monthly Rent", "Move-in Total", "Slots", "Status" }, rows);
            if (rows.Count > 0)
            {
                Ui.Note("Choose View Boarding House Details to see the downpayment, advance and security deposit of each room.");
            }
        }
    }
}
