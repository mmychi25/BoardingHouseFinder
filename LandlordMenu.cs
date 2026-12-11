using System;
using System.Collections;
using System.Globalization;

namespace BoardingHouseFinder2
{
    class LandlordMenu : Menu
    {
        public LandlordMenu(Database db, UserAccount user) : base(db, user)
        {
        }

        protected override bool CanHandle(BoardingHouse h)
        {
            return h.OwnerId == MyId;
        }

        public override void Run()
        {
            int choice = 0;
            while (choice != 15)
            {
                Ui.Title("Landlord Menu");
                ShowUnreadLine();
                Ui.Line("Pending reservations: {0}   Payments to confirm: {1}   Move-out requests: {2}   Open complaints: {3}   Unread inquiries: {4}",
                        ReservationsInMyHouses(Reservation.StatusPending).Count, WaitingPaymentRequests().Count,
                        MoveOutRequestsInMyHouses(true).Count, ComplaintsInMyHouses(true, true).Count, UnreadInquiries());
                choice = Ui.Choose(new string[] { "Dashboard", "Boarding House Management", "Room Management", "Tenant Management",
                                                  "Reservation Management", "Billing and Payments", "Complaint Management",
                                                  "Reports", "Chat / Inquiries", "My Caretakers", "Notifications", "My Profile",
                                                  "Announcements, Rules and FAQs", "My Recent Activity", "Log out" });
                try
                {
                    if (choice == 1)
                    {
                        RecordActivity("Dashboard");
                        ShowDashboard(true);
                    }
                    else if (choice == 2)
                    {
                        RecordActivity("Boarding House Management");
                        HouseManagement();
                    }
                    else if (choice == 3)
                    {
                        RecordActivity("Room Management");
                        RoomManagement();
                    }
                    else if (choice == 4)
                    {
                        RecordActivity("Tenant Management");
                        TenantManagement();
                    }
                    else if (choice == 5)
                    {
                        RecordActivity("Reservation Management");
                        ReservationManagement();
                    }
                    else if (choice == 6)
                    {
                        RecordActivity("Billing and Payments");
                        BillingMenu(true);
                    }
                    else if (choice == 7)
                    {
                        RecordActivity("Complaint Management");
                        ComplaintsMenu(true);
                    }
                    else if (choice == 8)
                    {
                        RecordActivity("Reports");
                        ReportsMenu();
                    }
                    else if (choice == 9)
                    {
                        RecordActivity("Chat / Inquiries");
                        StaffInbox();
                    }
                    else if (choice == 10)
                    {
                        RecordActivity("My Caretakers");
                        CaretakerManagement();
                    }
                    else if (choice == 11)
                    {
                        ShowNotifications();
                    }
                    else if (choice == 12)
                    {
                        ManageProfile();
                    }
                    else if (choice == 13)
                    {
                        ShowAnnouncements();
                    }
                    else if (choice == 14)
                    {
                        ShowMyActivity();
                    }
                    else if (choice == 15)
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

        private void HouseManagement()
        {
            int choice = 0;
            while (choice != 6)
            {
                Ui.Title("Boarding House Management");
                choice = Ui.Choose(new string[] { "Add Boarding House", "View My Boarding Houses", "View Boarding House Details",
                                                  "Update Boarding House", "Delete Boarding House", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        AddHouse();
                    }
                    else if (choice == 2)
                    {
                        DisplayHouses(MyHouses());
                    }
                    else if (choice == 3)
                    {
                        DisplayHouses(MyHouses());
                        BoardingHouse? h = AskHouse("view", true);
                        if (h != null)
                        {
                            ShowHouseDetails(h);
                        }
                    }
                    else if (choice == 4)
                    {
                        UpdateHouse();
                    }
                    else if (choice == 5)
                    {
                        DeleteHouse();
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void AddHouse()
        {
            Ui.Title("Add Boarding House");
            string name = InputHelper.ReadText("Boarding House Name: ");
            string school = InputHelper.ReadText("Nearby School (CIT, UC, UV, etc.): ");
            string barangay = InputHelper.ReadText("Barangay: ");
            string address = InputHelper.ReadText("Street / Landmark: ");
            string gender = InputHelper.ChooseFrom("Gender Policy", BoardingHouse.GenderPolicies);
            string amenities = InputHelper.ReadText("Amenities (example: WiFi, Kitchen, CR, Pets allowed): ");
            string security = InputHelper.ReadText("Security Features (example: CCTV, Guard, Gated, Curfew 10 PM): ");
            string rules = InputHelper.ReadText("House Rules: ");

            BoardingHouse h = db.Houses.Add(MyId, 0, name, barangay, address, school, gender, amenities, security, rules);
            db.NotifyRole(Role.Admin, "New listing '" + h.Name + "' (House " + h.Id + ") from " + SignedInAs.FullName + " is waiting for verification.");
            RecordActivity("Added boarding house " + h.Name);
            Ui.Success("Boarding house added! House ID: {0}", h.Id);
            Ui.Note("Add its rooms in Room Management. Renters will see it after the admin approves it.");
        }

        private void UpdateHouse()
        {
            DisplayHouses(MyHouses());
            BoardingHouse? h = AskHouse("update", true);
            if (h == null)
            {
                return;
            }

            int c = Ui.SelectOrCancel("What do you want to update?", new string[] { "Boarding House Name", "Nearby School", "Barangay",
                              "Street / Landmark", "Gender Policy", "Amenities", "Security Features", "House Rules" });

            if (c == 1)
            {
                h.Name = InputHelper.ReadText("New Boarding House Name: ");
            }
            else if (c == 2)
            {
                h.NearbySchool = InputHelper.ReadText("New Nearby School: ");
            }
            else if (c == 3)
            {
                h.Barangay = InputHelper.ReadText("New Barangay: ");
            }
            else if (c == 4)
            {
                h.Address = InputHelper.ReadText("New Street / Landmark: ");
            }
            else if (c == 5)
            {
                h.GenderPolicy = InputHelper.ChooseFrom("Gender Policy", BoardingHouse.GenderPolicies);
            }
            else if (c == 6)
            {
                h.Amenities = InputHelper.ReadText("New Amenities: ");
            }
            else if (c == 7)
            {
                h.Security = InputHelper.ReadText("New Security Features: ");
            }
            else
            {
                h.Rules = InputHelper.ReadText("New House Rules: ");
            }

            if (h.Verification == BoardingHouse.VerifyRejected)
            {
                h.Verification = BoardingHouse.VerifyPending;
                db.NotifyRole(Role.Admin, "Listing '" + h.Name + "' (House " + h.Id + ") was updated and sent back for verification.");
                Ui.Note("This listing was rejected before, so it was sent back to the admin for verification.");
            }

            RecordActivity("Updated boarding house " + h.Name);
            Ui.Success("Listing updated successfully!");
        }

        private void DeleteHouse()
        {
            DisplayHouses(MyHouses());
            BoardingHouse? h = AskHouse("delete", true);
            if (h == null)
            {
                return;
            }

            int tenants = db.TenantsOfHouse(h.Id).Count;
            int openReservations = 0;
            int bills = 0;
            foreach (Room r in db.Rooms.OfHouse(h.Id))
            {
                bills = bills + db.Bills.ForRoom(r.Id).Count;
                foreach (Reservation res in db.Reservations.ForRoom(r.Id))
                {
                    if (res.IsOpen)
                    {
                        openReservations = openReservations + 1;
                    }
                }
            }

            if (tenants > 0 || openReservations > 0 || bills > 0)
            {
                Ui.Error("House {0} still has {1} tenant(s), {2} open reservation(s) and {3} bill(s).", h.Id, tenants, openReservations, bills);
                Ui.Error("Deleting it now would leave those records pointing at nothing.");
                return;
            }

            if (!InputHelper.ReadYesNo("Are you sure? (y/n): "))
            {
                Ui.Line("Delete cancelled.");
                return;
            }

            foreach (Room r in db.Rooms.OfHouse(h.Id))
            {
                db.Rooms.Remove(r);
            }
            db.Houses.Remove(h);
            RecordActivity("Deleted boarding house " + h.Name);
            Ui.Success("Record deleted.");
        }

        private void RoomManagement()
        {
            DisplayHouses(MyHouses());
            BoardingHouse? h = AskHouse("manage rooms of", true);
            if (h == null)
            {
                return;
            }

            int choice = 0;
            while (choice != 6)
            {
                Ui.Title("Room Management - " + h.Name);
                choice = Ui.Choose(new string[] { "Add Room", "View Rooms", "Update Room", "Delete Room",
                                                  "Set / Clear Under Maintenance", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        AddRoom(h);
                    }
                    else if (choice == 2)
                    {
                        DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms of " + h.Name);
                        Ui.Note("Status updates by itself: Available, Reserved, Occupied or Under Maintenance.");
                    }
                    else if (choice == 3)
                    {
                        UpdateRoom(h);
                    }
                    else if (choice == 4)
                    {
                        DeleteRoom(h);
                    }
                    else if (choice == 5)
                    {
                        ToggleMaintenance(h);
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private string AskRoomNumber(BoardingHouse h)
        {
            while (true)
            {
                string number = InputHelper.ReadText("Room Number: ");
                if (db.Rooms.FindByNumber(h.Id, number) == null)
                {
                    return number;
                }
                Ui.Error("Room {0} already exists in this boarding house.", number);
            }
        }

        private void AddRoom(BoardingHouse h)
        {
            Ui.Title("Add Room");
            string number = AskRoomNumber(h);
            string type = InputHelper.ChooseFrom("Room Type", Room.Types);
            int capacity = AskCapacityFor(type, 2);
            bool wholeRoom = AskWholeRoomPrices(capacity);
            double rent = AskPrice("Monthly Rent", false, capacity, wholeRoom);
            double down = AskPrice("Downpayment", true, capacity, wholeRoom);
            double advance = AskPrice("Advance Deposit", true, capacity, wholeRoom);
            double security = AskPrice("Security Deposit", true, capacity, wholeRoom);

            Room r;
            if (wholeRoom)
            {
                r = db.Rooms.Add(h.Id, number, type, Math.Max(1, Room.ShareOf(rent, capacity)), 0, 0, 0, capacity);
                r.SetWholeRoomTotals(new double[] { rent, down, advance, security });
                ShowShares(r);
            }
            else
            {
                r = db.Rooms.Add(h.Id, number, type, rent, down, advance, security, capacity);
            }

            RecordActivity("Added room " + r.RoomNumber + " to " + h.Name);
            Ui.Success("Room added! Room ID: {0}", r.Id);
            if (capacity > 1)
            {
                Ui.Note("Each renter pays {0} rent per month and {1} to move in.", Money(r.MonthlyRent), Money(r.MoveInTotal));
            }
        }

        private int AskCapacityFor(string type, int lowest)
        {
            if (type == Room.TypeSingle)
            {
                Ui.Note("Single room: the capacity is set to 1 renter.");
                return 1;
            }
            lowest = Math.Max(2, lowest);
            return InputHelper.ReadInt("Capacity (" + lowest + "-20 renters): ", lowest, 20);
        }

        private void ShowShares(Room r)
        {
            double[]? totals = r.WholeRoomTotals();
            if (totals == null)
            {
                return;
            }

            string[] labels = new string[] { "Monthly Rent", "Downpayment", "Advance Deposit", "Security Deposit" };
            double[] shares = new double[] { r.MonthlyRent, r.Downpayment, r.AdvanceDeposit, r.SecurityDeposit };
            for (int i = 0; i < 4; i++)
            {
                if (totals[i] <= 0)
                {
                    continue;
                }
                Ui.Note("{0}: {1} / {2} slots = {3} per person.", labels[i], Money(totals[i]), r.Capacity, Money(shares[i]));
                if (Math.Abs(shares[i] * r.Capacity - totals[i]) >= 0.005)
                {
                    Ui.Warn("  Rounded to whole pesos, so {0} renters pay {1} in total, not {2}.", r.Capacity,
                            Money(shares[i] * r.Capacity), Money(totals[i]));
                }
            }
        }

        private bool AskWholeRoomPrices(int capacity)
        {
            if (capacity <= 1)
            {
                return false;
            }

            Ui.Note("This room has {0} slots. Each renter is billed their own share for their slot.", capacity);
            string[] ways = new string[] { "Enter the price per person",
                                           "Enter the price of the whole room (divided by " + capacity + " for each person)" };
            return Ui.SelectOrCancel("How do you want to enter the prices?", ways) == 2;
        }

        private double AskPrice(string label, bool allowZero, int capacity, bool wholeRoom)
        {
            string none = allowZero ? " (0 if none)" : "";
            if (!wholeRoom)
            {
                string each = capacity > 1 ? " per person" : "";
                return InputHelper.ReadAmount(label + each + none + ": ", allowZero);
            }

            return InputHelper.ReadAmount(label + " for the whole room" + none + ": ", allowZero);
        }

        private void UpdateRoom(BoardingHouse h)
        {
            DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms of " + h.Name);
            Room? r = AskRoom(h, "update");
            if (r == null)
            {
                return;
            }

            int c = Ui.SelectOrCancel("What do you want to update?", new string[] { "Room Number", "Room Type", "Monthly Rent",
                              "Downpayment", "Advance Deposit", "Security Deposit", "Capacity" });

            if (c == 1)
            {
                r.RoomNumber = AskRoomNumber(h);
            }
            else if (c == 2)
            {
                string newType = InputHelper.ChooseFrom("Room Type", Room.Types);
                int occupied = db.TenantCount(r) + db.HeldSlots(r, null);
                if (newType == Room.TypeSingle && occupied > 1)
                {
                    Ui.Error("Room {0} has {1} renters (living there or with a paid reservation), so it cannot become a Single room.",
                             r.RoomNumber, occupied);
                    return;
                }

                bool wasSingle = r.RoomType == Room.TypeSingle;
                r.RoomType = newType;
                if (newType == Room.TypeSingle || wasSingle)
                {
                    int oldCapacity = r.Capacity;
                    r.Capacity = AskCapacityFor(newType, occupied);
                    if (r.IsWholeRoomPriced && r.Capacity != oldCapacity)
                    {
                        r.ApplyWholeRoomTotals();
                        Ui.Note("The prices were entered for the whole room, so they were divided again by {0}.", r.Capacity);
                        ShowShares(r);
                    }
                }
            }
            else if (c == 7 && r.RoomType == Room.TypeSingle)
            {
                Ui.Error("A Single room always has a capacity of 1. Change the Room Type to Bedspace or Shared first.");
                return;
            }
            else if (c >= 3 && c <= 6)
            {
                string[] labels = new string[] { "New Monthly Rent", "New Downpayment", "New Advance Deposit", "New Security Deposit" };
                int which = c - 3;
                if (r.Capacity > 1)
                {
                    Ui.Note("Prices of this room are currently entered {0}.", r.IsWholeRoomPriced ? "for the whole room" : "per person");
                }
                bool wholeRoom = AskWholeRoomPrices(r.Capacity);
                double amount = AskPrice(labels[which], which != 0, r.Capacity, wholeRoom);

                if (wholeRoom)
                {
                    double[] totals = r.CurrentTotals();
                    totals[which] = amount;
                    r.SetWholeRoomTotals(totals);
                    ShowShares(r);
                }
                else
                {
                    if (r.IsWholeRoomPriced)
                    {
                        r.WholeRoomPrices = "";
                        Ui.Note("This room is now priced per person, so its prices stay the same if the capacity changes.");
                    }
                    if (which == 0)
                    {
                        r.MonthlyRent = amount;
                    }
                    else if (which == 1)
                    {
                        r.Downpayment = amount;
                    }
                    else if (which == 2)
                    {
                        r.AdvanceDeposit = amount;
                    }
                    else
                    {
                        r.SecurityDeposit = amount;
                    }
                }
            }
            else
            {
                int lowest = Math.Max(2, db.TenantCount(r) + db.HeldSlots(r, null));
                int oldCapacity = r.Capacity;
                double oldRent = r.MonthlyRent;
                double oldMoveIn = r.MoveInTotal;
                r.Capacity = InputHelper.ReadInt("New Capacity (" + lowest + "-20): ", lowest, 20);

                if (r.IsWholeRoomPriced && r.Capacity != oldCapacity)
                {
                    r.ApplyWholeRoomTotals();
                    Ui.Note("The prices were entered for the whole room, so they were divided again by {0}:", r.Capacity);
                    Ui.Note("  Rent per person: {0} -> {1}   Move-in per person: {2} -> {3}",
                            Money(oldRent), Money(r.MonthlyRent), Money(oldMoveIn), Money(r.MoveInTotal));
                    ShowShares(r);
                }
                else if (r.Capacity > 1 && r.Capacity != oldCapacity)
                {
                    Ui.Note("The prices of this room are per person, so they stay the same: {0} rent per person.", Money(r.MonthlyRent));
                }
            }

            RecordActivity("Updated room " + r.RoomNumber + " of " + h.Name);
            Ui.Success("Room updated successfully!");
            Ui.Note("Bills that were already issued keep their old amount.");
        }

        private void DeleteRoom(BoardingHouse h)
        {
            DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms of " + h.Name);
            Room? r = AskRoom(h, "delete");
            if (r == null)
            {
                return;
            }

            int open = 0;
            foreach (Reservation res in db.Reservations.ForRoom(r.Id))
            {
                if (res.IsOpen)
                {
                    open = open + 1;
                }
            }

            if (db.TenantCount(r) > 0 || open > 0 || db.Bills.ForRoom(r.Id).Count > 0)
            {
                Ui.Error("Room {0} has tenants, open reservations or bills, so it cannot be deleted.", r.RoomNumber);
                Ui.Note("You can set it as Under Maintenance instead so nobody can reserve it.");
                return;
            }

            if (InputHelper.ReadYesNo("Are you sure? (y/n): "))
            {
                db.Rooms.Remove(r);
                RecordActivity("Deleted room " + r.RoomNumber + " of " + h.Name);
                Ui.Success("Record deleted.");
            }
            else
            {
                Ui.Line("Delete cancelled.");
            }
        }

        private void ToggleMaintenance(BoardingHouse h)
        {
            DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms of " + h.Name);
            Room? r = AskRoom(h, "change");
            if (r == null)
            {
                return;
            }

            r.UnderMaintenance = !r.UnderMaintenance;
            if (r.UnderMaintenance)
            {
                foreach (UserAccount t in db.Accounts.TenantsOfRoom(r.Id))
                {
                    db.Notify(t.Id, "Room " + r.RoomNumber + " of " + h.Name + " is now under maintenance.");
                }
                Ui.Success("Room {0} is now Under Maintenance. Nobody can reserve it.", r.RoomNumber);
            }
            else
            {
                Ui.Success("Room {0} is open again.", r.RoomNumber);
            }
            RecordActivity("Changed maintenance status of room " + r.RoomNumber + " of " + h.Name);
        }

        private void ReservationManagement()
        {
            int choice = 0;
            while (choice != 6)
            {
                Ui.Title("Reservation Management");
                Ui.Note("A request is approved and the renter checked in once the full move-in total (downpayment, advance and security deposit) is paid.");
                choice = Ui.Choose(new string[] { "View Pending Requests", "View All Reservations", "View Reservation Details",
                                                  "Approve a Request", "Reject a Request", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayReservations(ReservationsInMyHouses(Reservation.StatusPending), "Pending Requests", false);
                    }
                    else if (choice == 2)
                    {
                        DisplayReservations(ReservationsInMyHouses(""), "All Reservations", false);
                    }
                    else if (choice == 3)
                    {
                        ArrayList all = ReservationsInMyHouses("");
                        DisplayReservations(all, "All Reservations", false);
                        Reservation? r = Ui.Pick<Reservation>("Choose a reservation to view", all, ReservationLabel);
                        if (r != null)
                        {
                            ShowReservationDetails(r, false);
                        }
                    }
                    else if (choice == 4 || choice == 5)
                    {
                        DecideReservation(choice == 4);
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void DecideReservation(bool approve)
        {
            ArrayList pending = ReservationsInMyHouses(Reservation.StatusPending);
            if (pending.Count == 0)
            {
                Ui.Line("There is no pending request.");
                return;
            }

            DisplayReservations(pending, "Pending Requests", false);
            string verb = approve ? "approve" : "reject";
            Reservation? res = Ui.Pick<Reservation>("Choose a request to " + verb, pending, ReservationLabel);
            if (res == null)
            {
                return;
            }

            Room? room = db.Rooms.FindById(res.RoomId);
            string place = "room " + db.RoomLabel(res.RoomId) + " of " + HouseNameOfRoom(res.RoomId);
            ShowReservationDetails(res, false);

            if (approve)
            {
                if (room == null || !db.SlotAvailableFor(res))
                {
                    Ui.Error("The room has no free slot left. Reject the request or free a slot first.");
                    return;
                }

                if (!db.ReservationFeePaid(res))
                {
                    ArrayList bills = db.IssueReservationBills(res);
                    Ui.Warn("{0} has not paid the full move-in total yet ({1} left).", db.NameOf(res.RenterId), Money(db.ReservationLeft(res)));

                    foreach (Bill b in bills)
                    {
                        foreach (PaymentRequest sent in db.PaymentRequests.WaitingForBill(b.Id))
                        {
                            if (sent.IsWaiting && res.Status == Reservation.StatusPending)
                            {
                                Ui.Note("The renter sent a payment in the app that is waiting for your confirmation.");
                                DecidePaymentRequest(sent);
                            }
                        }
                    }

                    if (!db.ReservationFeePaid(res) && res.Status == Reservation.StatusPending &&
                        InputHelper.ReadYesNo("Did the renter pay the move-in total to you in person? Record it (y/n): "))
                    {
                        RecordMoveInPayment(res);
                    }

                    if (res.Status != Reservation.StatusPending)
                    {
                        return;
                    }

                    if (!db.ReservationFeePaid(res))
                    {
                        db.Notify(res.RenterId, "Reservation #" + res.Id + " for " + place + ": please pay the move-in total of " +
                                                Money(db.ReservationLeft(res)) + " so you can move in.");
                        Ui.Error("Not approved. The renter moves in once the full move-in total is paid.");
                        return;
                    }
                }

                string reply = InputHelper.ReadOptionalText("Message to the Renter (optional): ");
                res.Status = Reservation.StatusApproved;
                res.Reply = reply;
                res.DateDecided = DateText.Today();
                db.Notify(res.RenterId, "Your reservation #" + res.Id + " for " + place + " was approved. " + reply);
                RecordActivity("Approved reservation " + res.Id);
                Ui.Success("Reservation {0} approved! Checking in {1} now.", res.Id, db.NameOf(res.RenterId));
                CheckInReservation(res);
            }
            else
            {
                string reason = InputHelper.ReadText("Reason for Rejecting: ");
                res.Status = Reservation.StatusRejected;
                res.Reply = reason;
                res.DateDecided = DateText.Today();
                db.Notify(res.RenterId, "Your reservation #" + res.Id + " for " + place + " was rejected. Reason: " + reason);
                RecordActivity("Rejected reservation " + res.Id);
                Ui.Success("Reservation {0} rejected.", res.Id);

                string refund = db.CloseReservationFee(res);
                if (refund != "")
                {
                    Ui.Warn(refund);
                }
            }
        }

        private void ReportsMenu()
        {
            ReportGenerator report = new ReportGenerator(db, MyHouses(), "Boarding houses of " + SignedInAs.FullName);
            int choice = 0;
            while (choice != 4)
            {
                Ui.Title("Reports");
                choice = Ui.Choose(new string[] { "Income Report", "Occupancy Rate Report", "Payment History", "Back" });
                try
                {
                    ReportDoc? doc = null;
                    if (choice == 1)
                    {
                        doc = report.Income(InputHelper.ChooseYear());
                    }
                    else if (choice == 2)
                    {
                        doc = report.Occupancy();
                    }
                    else if (choice == 3)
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

        private void DisplayCaretakers(ArrayList list)
        {
            ArrayList rows = new ArrayList();
            foreach (UserAccount c in list)
            {
                string houses = "";
                foreach (BoardingHouse h in db.Houses.CaredBy(c.Id))
                {
                    if (houses != "")
                    {
                        houses = houses + ", ";
                    }
                    houses = houses + h.Name;
                }
                if (houses == "")
                {
                    houses = "None Yet";
                }

                string record = "No";
                if (c.CanRecordPayments)
                {
                    record = "Yes";
                }

                rows.Add(new string[] { Num(c.Id), c.Username, c.FullName, c.ContactNumber, houses, record, c.Status });
            }

            Ui.ShowTable("My Caretakers", new string[] { "ID", "Username", "Full Name", "Contact", "Boarding House",
                                                         "Can Record Payments", "Status" }, rows);
        }

        private UserAccount? AskMyCaretaker(string verb)
        {
            return Ui.Pick<UserAccount>("Choose a caretaker to " + verb, db.Accounts.CaretakersOf(MyId),
                delegate (UserAccount c) { return c.FullName + "  (" + c.Username + ")  ·  " + c.Status; });
        }

        private void CaretakerManagement()
        {
            int choice = 0;
            while (choice != 7)
            {
                Ui.Title("My Caretakers");
                choice = Ui.Choose(new string[] { "View My Caretakers", "Register a Caretaker", "Assign Caretaker to a Boarding House",
                                                  "Remove Caretaker from a Boarding House", "Allow / Stop Recording Payments",
                                                  "Activate / Deactivate Caretaker", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayCaretakers(db.Accounts.CaretakersOf(MyId));
                    }
                    else if (choice == 2)
                    {
                        try
                        {
                            bool canRecord = InputHelper.ReadYesNo("Allow this caretaker to record payments? (y/n): ");
                            UserAccount? c = Registration.CreateAccount(db, Role.Caretaker, UserAccount.StatusActive, MyId, canRecord);
                            if (c != null)
                            {
                                RecordActivity("Registered caretaker " + c.Username);
                                Ui.Success("Caretaker account created! Caretaker ID: {0}, username: {1}", c.Id, c.Username);
                                Ui.Note("Give them the username and password, then assign them to a boarding house.");
                                Ui.Note("They can change the username later in My Profile.");
                                Registration.WaitBeforeLeaving("Back to My Caretakers");
                            }
                        }
                        finally
                        {
                            InputHelper.ClearScreen();
                        }
                    }
                    else if (choice == 3)
                    {
                        DisplayHouses(MyHouses());
                        BoardingHouse? h = AskHouse("assign a caretaker to", true);
                        if (h == null)
                        {
                            continue;
                        }
                        DisplayCaretakers(db.Accounts.CaretakersOf(MyId));
                        UserAccount? c = AskMyCaretaker("assign");
                        if (c != null)
                        {
                            h.CaretakerId = c.Id;
                            db.Notify(c.Id, "You are now the caretaker of " + h.Name + ".");
                            RecordActivity("Assigned caretaker " + c.Username + " to " + h.Name);
                            Ui.Success("{0} is now the caretaker of {1}.", c.FullName, h.Name);
                        }
                    }
                    else if (choice == 4)
                    {
                        DisplayHouses(MyHouses());
                        BoardingHouse? h = AskHouse("remove the caretaker from", true);
                        if (h == null)
                        {
                            continue;
                        }
                        if (h.CaretakerId == 0)
                        {
                            Ui.Line("{0} has no caretaker.", h.Name);
                            continue;
                        }
                        db.Notify(h.CaretakerId, "You are no longer the caretaker of " + h.Name + ".");
                        h.CaretakerId = 0;
                        RecordActivity("Removed the caretaker of " + h.Name);
                        Ui.Success("{0} has no caretaker now.", h.Name);
                    }
                    else if (choice == 5)
                    {
                        DisplayCaretakers(db.Accounts.CaretakersOf(MyId));
                        UserAccount? c = AskMyCaretaker("change");
                        if (c != null)
                        {
                            c.CanRecordPayments = !c.CanRecordPayments;
                            string now = "can no longer";
                            if (c.CanRecordPayments)
                            {
                                now = "can now";
                            }
                            db.Notify(c.Id, "You " + now + " record payments.");
                            RecordActivity("Changed payment permission of " + c.Username);
                            Ui.Success("{0} {1} record payments.", c.FullName, now);
                        }
                    }
                    else if (choice == 6)
                    {
                        DisplayCaretakers(db.Accounts.CaretakersOf(MyId));
                        UserAccount? c = AskMyCaretaker("activate or deactivate");
                        if (c != null)
                        {
                            if (c.Status == UserAccount.StatusActive)
                            {
                                c.Status = UserAccount.StatusDeactivated;
                            }
                            else
                            {
                                c.Status = UserAccount.StatusActive;
                            }
                            RecordActivity("Set caretaker " + c.Username + " to " + c.Status);
                            Ui.Success("{0} is now {1}.", c.FullName, c.Status);
                        }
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
