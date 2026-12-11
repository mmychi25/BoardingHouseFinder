using System;
using System.Collections;
using System.Globalization;

namespace BoardingHouseFinder2
{
    class GuestMenu : Menu
    {
        public GuestMenu(Database db) : base(db, null)
        {
        }

        public override void Run()
        {
            Ui.Note("You are browsing as a guest. Register as a renter to reserve a room, chat with landlords and write reviews.");
            SearchListings();
        }
    }

    class RenterMenu : Menu
    {
        public RenterMenu(Database db, UserAccount user) : base(db, user)
        {
        }

        public override void Run()
        {
            ShowDueReminders();

            int choice = 0;
            while (choice != 14)
            {
                Ui.Title("Renter Menu");
                ShowUnreadLine();
                choice = Ui.Choose(new string[] { "Search Boarding Houses", "Reserve a Room", "Inquire / Chat with Landlord",
                                                  "My Reservations", "My Rent Dashboard", "Pay a Bill",
                                                  "Complaint / Maintenance Request", "Rate and Review", "Notifications",
                                                  "My Profile", "Announcements, Rules and FAQs", "My Recent Activity",
                                                  "Move Out", "Log out" });
                try
                {
                    if (choice == 1)
                    {
                        RecordActivity("Search Boarding Houses");
                        SearchListings();
                    }
                    else if (choice == 2)
                    {
                        RecordActivity("Reserve a Room");
                        ReserveRoom();
                    }
                    else if (choice == 3)
                    {
                        RecordActivity("Inquire / Chat with Landlord");
                        ChatMenu();
                    }
                    else if (choice == 4)
                    {
                        RecordActivity("My Reservations");
                        MyReservations();
                    }
                    else if (choice == 5)
                    {
                        RecordActivity("My Rent Dashboard");
                        RentDashboard();
                    }
                    else if (choice == 6)
                    {
                        RecordActivity("Pay a Bill");
                        PayMenu();
                    }
                    else if (choice == 7)
                    {
                        RecordActivity("Complaint / Maintenance Request");
                        ComplaintMenu();
                    }
                    else if (choice == 8)
                    {
                        RecordActivity("Rate and Review");
                        WriteReview();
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
                        ShowAnnouncements();
                    }
                    else if (choice == 12)
                    {
                        ShowMyActivity();
                    }
                    else if (choice == 13)
                    {
                        RecordActivity("Move Out");
                        MoveOutMenu();
                    }
                    else if (choice == 14)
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

        private void PayMenu()
        {
            int choice = 0;
            while (choice != 3)
            {
                Ui.Title("Pay a Bill");
                Ui.Note("Send your payment here. Your landlord or caretaker checks it, then your bill is marked paid and you get a receipt.");
                choice = Ui.Choose(new string[] { "Pay a Bill", "My Sent Payments", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        PayBill();
                    }
                    else if (choice == 2)
                    {
                        DisplayPaymentRequests(db.PaymentRequests.ForRenter(MyId), "My Sent Payments", true);
                        Ui.Note("Confirmed payments also appear with their receipt in My Rent Dashboard.");
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void MoveOutMenu()
        {
            int choice = 0;
            while (choice != 4)
            {
                Ui.Title("Move Out");
                Ui.Note("Ask to move out here. Your landlord or caretaker approves it, then you are checked out.");
                choice = Ui.Choose(new string[] { "Request to Move Out", "Cancel My Move-out Request", "My Move-out Requests", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        RequestMoveOut();
                    }
                    else if (choice == 2)
                    {
                        CancelMoveOut();
                    }
                    else if (choice == 3)
                    {
                        DisplayMoveOutRequests(db.MoveOuts.ForRenter(MyId), "My Move-out Requests", true);
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void RequestMoveOut()
        {
            UserAccount me = SignedInAs;
            if (!me.IsTenant)
            {
                Ui.Error("You are not checked in to any room, so there is nothing to move out of.");
                return;
            }

            MoveOutRequest? waiting = db.MoveOuts.WaitingFor(MyId);
            if (waiting != null)
            {
                Ui.Warn("You already sent move-out request #{0} (move-out date {1}). It is waiting for approval.",
                        waiting.Id, waiting.MoveOutDate);
                return;
            }

            if (!HasNoBalance(me, true))
            {
                return;
            }

            BoardingHouse? h = db.HouseOfRoom(me.RoomId);
            string place = "room " + db.RoomLabel(me.RoomId) + " of " + HouseNameOfRoom(me.RoomId);
            string date = InputHelper.ReadDate("Move-out Date (yyyy-MM-dd): ", true);
            string reason = InputHelper.ReadOptionalText("Reason (optional): ");
            if (!InputHelper.ReadYesNo("Send a request to move out of " + place + " on " + date + "? (y/n): "))
            {
                Ui.Line("Move-out request not sent.");
                return;
            }

            MoveOutRequest req = db.MoveOuts.Add(MyId, me.RoomId, h == null ? 0 : h.Id, date, FileHandler.Clean(reason));
            if (h != null)
            {
                db.NotifyHouseStaff(h, me.FullName + " asked to move out of " + place + " on " + date +
                                       ". Approve it in Tenant Management.");
            }
            RecordActivity("Sent move-out request #" + req.Id);
            Ui.Success("Move-out request sent! Request ID: {0}.", req.Id);
            Ui.Note("You will get a notification when your landlord or caretaker answers. Keep your bills paid until then.");
        }

        private void CancelMoveOut()
        {
            MoveOutRequest? waiting = db.MoveOuts.WaitingFor(MyId);
            if (waiting == null)
            {
                Ui.Line("You have no move-out request waiting for approval.");
                return;
            }

            if (!InputHelper.ReadYesNo("Cancel move-out request #" + waiting.Id + " (move-out date " + waiting.MoveOutDate + ")? (y/n): "))
            {
                return;
            }

            waiting.Status = MoveOutRequest.StatusCancelled;
            waiting.Reply = "Cancelled by the renter.";
            waiting.DateDecided = DateText.Today();
            BoardingHouse? h = db.Houses.FindById(waiting.HouseId);
            if (h != null)
            {
                db.NotifyHouseStaff(h, SignedInAs.FullName + " cancelled move-out request #" + waiting.Id + ".");
            }
            RecordActivity("Cancelled move-out request #" + waiting.Id);
            Ui.Success("Move-out request {0} cancelled. You are staying.", waiting.Id);
        }

        private double LeftToSend(Bill b)
        {
            double left = db.BillBalance(b) - db.PaymentRequests.WaitingTotal(b.Id);
            if (left < 0.005)
            {
                return 0;
            }
            return left;
        }

        private void PayBill()
        {
            foreach (Reservation r in db.Reservations.ForRenter(MyId))
            {
                if (!r.IsOpen)
                {
                    continue;
                }
                double sendable = 0;
                foreach (Bill b in db.ReservationBills(r))
                {
                    if (!b.IsPaid)
                    {
                        sendable = sendable + LeftToSend(b);
                    }
                }
                if (sendable <= 0)
                {
                    continue;
                }

                string[] ways = new string[] { "Pay the whole move-in total (" + Money(sendable) + ") for reservation #" + r.Id,
                                               "Pay one bill at a time", "Back" };
                int way = Ui.Select("How do you want to pay?", ways);
                if (way == 1)
                {
                    PayMoveInTogether(r);
                    return;
                }
                if (way == 3)
                {
                    return;
                }
                break;
            }

            ArrayList payable = new ArrayList();
            foreach (Bill b in db.Bills.ForTenant(MyId))
            {
                if (!b.IsPaid && LeftToSend(b) > 0)
                {
                    payable.Add(b);
                }
            }

            if (payable.Count == 0)
            {
                Ui.Line("You have no bill to pay right now. Payments you already sent are in My Sent Payments.");
                return;
            }

            DisplayBills(payable, "Bills to Pay");
            Bill? bill = Ui.Pick<Bill>("Choose the bill you want to pay", payable,
                delegate (Bill b) { return db.BillLabel(b.Id) + "  ·  " + Money(LeftToSend(b)) + " to pay  ·  due " + b.DueDate; });
            if (bill == null)
            {
                return;
            }

            PayThisBill(bill);
        }

        private bool RoomStillHasSlot(Reservation r)
        {
            if (db.SlotAvailableFor(r))
            {
                return true;
            }
            Ui.Error("Sorry, room {0} of {1} has no free slot left. Other renters already paid for the remaining slots.",
                     db.RoomLabel(r.RoomId), HouseNameOfRoom(r.RoomId));
            Ui.Note("Nothing was sent. Cancel this reservation in My Reservations and reserve another room.");
            return false;
        }

        private void PayThisBill(Bill bill)
        {
            foreach (Reservation r in db.Reservations.ForRenter(MyId))
            {
                if (r.IsOpen && db.IsReservationBill(r, bill) && !RoomStillHasSlot(r))
                {
                    return;
                }
            }

            BoardingHouse? h = db.Houses.FindById(bill.HouseId);
            double left = LeftToSend(bill);
            if (left <= 0)
            {
                Ui.Line("Nothing is left to pay on this bill.");
                return;
            }

            ArrayList info = new ArrayList();
            info.Add(Ui.Pair("Payment For", db.BillLabel(bill.Id)));
            info.Add(Ui.Pair("Amount to Pay", Money(left)));
            info.Add(Ui.Pair("Due Date", bill.DueDate));
            if (h != null)
            {
                info.Add(Ui.Pair("Pay To (Landlord)", db.ContactLine(h.OwnerId)));
                if (h.CaretakerId != 0)
                {
                    info.Add(Ui.Pair("Or Caretaker", db.ContactLine(h.CaretakerId)));
                }
            }
            Ui.ShowCard("Bill", info);

            string method = InputHelper.ChooseFrom("How did you pay?", new string[] { "GCash", "Cash (handed to the landlord or caretaker)" });
            string reference = "";
            if (method == "GCash")
            {
                Ui.Note("Send the money to the landlord's GCash number above first, then enter the reference number from your GCash receipt.");
                reference = AskGCashReference();
            }
            else
            {
                method = Payment.MethodCash;
            }

            double amount = left;
            if (!InputHelper.ReadYesNo("Pay the full " + Money(left) + "? (y/n): "))
            {
                amount = InputHelper.ReadAmount("Amount you paid: ", false);
                if (amount > left + 0.005)
                {
                    Ui.Error("That is more than the {0} left on this bill. Nothing was sent.", Money(left));
                    return;
                }
            }

            if (!InputHelper.ReadYesNo("Send this payment of " + Money(amount) + " (" + method + ") for confirmation? (y/n): "))
            {
                Ui.Line("Payment not sent.");
                return;
            }

            PaymentRequest req = db.PaymentRequests.Add(bill.Id, MyId, bill.HouseId, amount, method, reference);
            if (h != null)
            {
                string refText = reference == "" ? "" : ", ref " + reference;
                db.NotifyHouseStaff(h, SignedInAs.FullName + " sent a payment of " + Money(amount) + " (" + method + refText +
                                       ") for " + db.BillLabel(bill.Id) + ". Please confirm it in Billing and Payments.");
            }
            RecordActivity("Sent payment #" + req.Id + " for " + db.BillLabel(bill.Id));
            Ui.Success("Payment sent! It is now waiting for your landlord or caretaker to confirm it.");
            Ui.Note("You will get a notification and a receipt once it is confirmed.");
        }

        private string AskGCashReference()
        {
            while (true)
            {
                string text = InputHelper.ReadText("GCash Reference No: ").Replace(" ", "");
                bool digits = text.Length >= 6;
                foreach (char c in text)
                {
                    if (!char.IsDigit(c))
                    {
                        digits = false;
                    }
                }
                if (!digits)
                {
                    Ui.Error("Enter the reference number from your GCash receipt (numbers only).");
                    continue;
                }
                if (ReferenceAlreadyUsed(text))
                {
                    Ui.Error("That reference number was already used for another payment.");
                    continue;
                }
                return text;
            }
        }

        private bool ReferenceAlreadyUsed(string reference)
        {
            foreach (Payment p in db.Payments.GetAll())
            {
                if (p.Reference == reference)
                {
                    return true;
                }
            }
            foreach (PaymentRequest p in db.PaymentRequests.GetAll())
            {
                if (p.Reference == reference && p.Status != PaymentRequest.StatusRejected && p.Status != PaymentRequest.StatusCancelled)
                {
                    return true;
                }
            }
            return false;
        }

        private void ShowDueReminders()
        {
            foreach (Bill b in db.Bills.ForTenant(MyId))
            {
                if (b.IsPaid)
                {
                    continue;
                }

                if (b.IsOverdue)
                {
                    Ui.Error("Overdue: {0} - balance of {1} was due on {2}.", db.BillLabel(b.Id), Money(db.BillBalance(b)), b.DueDate);
                }
                else if (DateText.DaysUntil(b.DueDate) <= 3)
                {
                    Ui.Warn("Reminder: {0} - balance of {1} is due on {2}.", db.BillLabel(b.Id), Money(db.BillBalance(b)), b.DueDate);
                }
            }
        }

        private void ReserveRoom()
        {
            UserAccount me = SignedInAs;
            if (me.IsTenant)
            {
                Ui.Error("You are already checked in to room {0}. Use Move Out in the Renter Menu first.", db.RoomLabel(me.RoomId));
                return;
            }

            Ui.Title("Reserve a Room");
            DisplayHousesForRenters(db.Houses.Approved());
            BoardingHouse? h = AskHouse("reserve in", false);
            if (h == null)
            {
                return;
            }
            if (!db.GenderAllowed(h, me))
            {
                Ui.Error("Sorry, {0} is {1}.", h.Name, h.GenderPolicy);
                return;
            }

            DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms of " + h.Name);
            Room? room = AskRoom(h, "reserve");
            if (room == null)
            {
                return;
            }
            if (db.FreeSlots(room) <= 0)
            {
                Ui.Error("Room {0} has no free slot right now ({1}).", room.RoomNumber, db.RoomStatus(room));
                return;
            }
            if (db.Reservations.OpenFor(me.Id, room.Id) != null)
            {
                Ui.Error("You already have a pending or approved reservation for this room.");
                return;
            }

            ArrayList info = new ArrayList();
            info.Add(Ui.Pair("Boarding House", h.Name));
            info.Add(Ui.Pair("Nearby School", h.NearbySchool));
            info.Add(Ui.Pair("Barangay", h.Barangay));
            info.Add(Ui.Pair("Room", room.RoomNumber + " (" + room.RoomType + ")"));
            info.Add(Ui.Pair("Monthly Rent", PerPerson(room, room.MonthlyRent)));
            info.Add(Ui.Pair("Downpayment", Money(room.Downpayment)));
            info.Add(Ui.Pair("Advance Deposit", Money(room.AdvanceDeposit)));
            info.Add(Ui.Pair("Security Deposit", Money(room.SecurityDeposit)));
            info.Add(Ui.Pair("Total to Move In", PerPerson(room, room.MoveInTotal)));
            info.Add(Ui.Pair("House Rules", h.Rules));
            if (room.MoveInTotal > 0)
            {
                info.Add(Ui.Pair("Pay Before Moving In", Money(room.MoveInTotal) + " (downpayment + advance deposit + security deposit)"));
            }
            Ui.ShowCard("Reservation Summary", info);

            if (room.MoveInTotal > 0)
            {
                Ui.Warn("To move in, you must first pay the full move-in total of {0}.", Money(room.MoveInTotal));
                Ui.Note("Pay it with GCash here or in Pay a Bill, or in cash to the landlord or caretaker. You move in once it is confirmed.");
            }

            string moveIn = InputHelper.ReadDate("Preferred Move-in Date (yyyy-MM-dd): ", true);
            string note = InputHelper.ReadOptionalText("Message to the Landlord (optional): ");
            if (!InputHelper.ReadYesNo("Send this reservation request? (y/n): "))
            {
                Ui.Line("Reservation not sent.");
                return;
            }

            Reservation r = db.Reservations.Add(me.Id, room.Id, moveIn, note, Reservation.StatusPending);
            ArrayList bills = db.IssueReservationBills(r);
            db.NotifyHouseStaff(h, "New reservation request #" + r.Id + " from " + me.FullName + " for room " +
                                   room.RoomNumber + " of " + h.Name + " (move-in " + moveIn + ").");
            Ui.Success("Reservation sent! Reservation ID: {0}.", r.Id);

            if (bills.Count > 0)
            {
                Bill first = (Bill)bills[0]!;
                db.Notify(me.Id, "Reservation #" + r.Id + ": pay the move-in total of " + Money(db.ReservationLeft(r)) +
                                 " on or before " + first.DueDate + ". You move in once the landlord or caretaker confirms it.");
                Ui.Warn("Next step: pay the move-in total of {0} on or before {1}.", Money(db.ReservationLeft(r)), first.DueDate);
                Ui.Note("Once your landlord or caretaker confirms the payment, you are checked in with nothing left to pay.");
                if (InputHelper.ReadYesNo("Pay the move-in total now? (y/n): "))
                {
                    PayMoveInTogether(r);
                }
                else
                {
                    Ui.Note("You can pay it later in Pay a Bill.");
                }
            }
            else
            {
                Ui.Note("This room has no move-in payment. You will be notified when the landlord answers.");
            }
        }

        private void PayMoveInTogether(Reservation r)
        {
            if (!RoomStillHasSlot(r))
            {
                return;
            }

            ArrayList toPay = new ArrayList();
            double total = 0;
            foreach (Bill b in db.ReservationBills(r))
            {
                double left = LeftToSend(b);
                if (!b.IsPaid && left > 0)
                {
                    toPay.Add(b);
                    total = total + left;
                }
            }

            if (toPay.Count == 0)
            {
                Ui.Line("Nothing is left to send for this reservation. Payments you already sent are in My Sent Payments.");
                return;
            }

            BoardingHouse? h = db.HouseOfRoom(r.RoomId);
            ArrayList info = new ArrayList();
            foreach (Bill b in toPay)
            {
                info.Add(Ui.Pair(b.BillType, Money(LeftToSend(b))));
            }
            info.Add(Ui.Pair("Total to Pay", Money(total)));
            if (h != null)
            {
                info.Add(Ui.Pair("Pay To (Landlord)", db.ContactLine(h.OwnerId)));
                if (h.CaretakerId != 0)
                {
                    info.Add(Ui.Pair("Or Caretaker", db.ContactLine(h.CaretakerId)));
                }
            }
            Ui.ShowCard("Move-in Payment for Reservation #" + r.Id, info);

            string method = InputHelper.ChooseFrom("How did you pay?", new string[] { "GCash", "Cash (handed to the landlord or caretaker)" });
            string reference = "";
            if (method == "GCash")
            {
                Ui.Note("Send {0} to the landlord's GCash number above first, then enter the reference number from your GCash receipt.", Money(total));
                reference = AskGCashReference();
            }
            else
            {
                method = Payment.MethodCash;
            }

            if (!InputHelper.ReadYesNo("Send this payment of " + Money(total) + " (" + method + ") for confirmation? (y/n): "))
            {
                Ui.Line("Payment not sent.");
                return;
            }

            foreach (Bill b in toPay)
            {
                db.PaymentRequests.Add(b.Id, MyId, b.HouseId, LeftToSend(b), method, reference);
            }
            if (h != null)
            {
                string refText = reference == "" ? "" : ", ref " + reference;
                db.NotifyHouseStaff(h, SignedInAs.FullName + " sent the move-in payment of " + Money(total) + " (" + method + refText +
                                       ") for reservation #" + r.Id + ". Confirm it in Billing and Payments to check them in.");
            }
            RecordActivity("Sent move-in payment of " + Money(total) + " for reservation #" + r.Id);
            Ui.Success("Payment sent! It is now waiting for your landlord or caretaker to confirm it.");
            Ui.Note("You are checked in as soon as it is confirmed. You will get a notification and receipts.");
        }

        private void MyReservations()
        {
            int choice = 0;
            while (choice != 3)
            {
                ArrayList mine = db.Reservations.ForRenter(MyId);
                DisplayReservations(mine, "My Reservations", true);
                choice = Ui.Choose(new string[] { "View Reservation Details", "Cancel a Reservation", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        Reservation? r = Ui.Pick<Reservation>("Choose a reservation to view", mine,
                            delegate (Reservation x) { return "#" + x.Id + "  ·  Room " + db.RoomLabel(x.RoomId) + ", " +
                                                              HouseNameOfRoom(x.RoomId) + "  ·  " + x.Status; });
                        if (r != null)
                        {
                            ShowReservationDetails(r, true);
                        }
                    }
                    else if (choice == 2)
                    {
                        CancelReservation(mine);
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void CancelReservation(ArrayList mine)
        {
            ArrayList open = new ArrayList();
            foreach (Reservation x in mine)
            {
                if (x.IsOpen)
                {
                    open.Add(x);
                }
            }
            if (open.Count == 0)
            {
                Ui.Line("You have no pending or approved reservation to cancel.");
                return;
            }

            Reservation? r = Ui.Pick<Reservation>("Choose a reservation to cancel", open,
                delegate (Reservation x) { return "Room " + db.RoomLabel(x.RoomId) + ", " + HouseNameOfRoom(x.RoomId) +
                                                  "  ·  move-in " + x.MoveInDate + "  ·  " + x.Status; });
            if (r == null)
            {
                return;
            }

            if (!InputHelper.ReadYesNo("Are you sure? (y/n): "))
            {
                Ui.Line("Cancel stopped.");
                return;
            }

            r.Status = Reservation.StatusCancelled;
            BoardingHouse? h = db.HouseOfRoom(r.RoomId);
            if (h != null)
            {
                db.NotifyHouseStaff(h, SignedInAs.FullName + " cancelled reservation #" + r.Id + ".");
            }
            Ui.Success("Reservation {0} cancelled.", r.Id);

            string refund = db.CloseReservationFee(r);
            if (refund != "")
            {
                Ui.Warn("You already paid or sent move-in money for this reservation. Please talk to the landlord about a refund.");
                if (h != null)
                {
                    db.NotifyHouseStaff(h, "Reservation #" + r.Id + " was cancelled. " + refund);
                }
            }
        }

        private void ChatMenu()
        {
            int choice = 0;
            while (choice != 3)
            {
                Ui.Title("Inquire / Chat with Landlord");
                choice = Ui.Choose(new string[] { "Send an Inquiry", "My Conversations", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayHousesForRenters(db.Houses.Approved());
                        BoardingHouse? h = AskHouse("ask about", false);
                        if (h != null)
                        {
                            OpenConversation(h.Id, MyId, true);
                        }
                    }
                    else if (choice == 2)
                    {
                        MyConversations();
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void MyConversations()
        {
            ArrayList mine = new ArrayList();
            foreach (int[] pair in db.Messages.Conversations())
            {
                if (pair[1] == MyId)
                {
                    mine.Add(pair);
                }
            }

            if (mine.Count == 0)
            {
                Ui.Line("You have no conversations yet.");
                return;
            }

            ArrayList rows = new ArrayList();
            int number = 0;
            foreach (int[] pair in mine)
            {
                number = number + 1;
                int unread = 0;
                foreach (Message m in db.Messages.Thread(pair[0], pair[1]))
                {
                    if (!m.ReadByRenter)
                    {
                        unread = unread + 1;
                    }
                }
                rows.Add(new string[] { Num(number), db.HouseName(pair[0]), Num(unread) });
            }

            Ui.ShowTable("My Conversations", new string[] { "No", "Boarding House", "Unread" }, rows);
            string[] options = new string[mine.Count + 1];
            for (int i = 0; i < rows.Count; i++)
            {
                string[] row = (string[])rows[i]!;
                options[i] = row[1] + "  ·  " + row[2] + " unread";
            }
            options[mine.Count] = "Back";

            int pick = Ui.Select("Choose a conversation to open", options);
            if (pick == options.Length)
            {
                return;
            }

            int[] chosen = (int[])mine[pick - 1]!;
            OpenConversation(chosen[0], MyId, true);
        }

        private void RentDashboard()
        {
            UserAccount me = SignedInAs;
            ArrayList info = new ArrayList();

            Room? room = db.Rooms.FindById(me.RoomId);
            BoardingHouse? h = db.HouseOfRoom(me.RoomId);
            if (me.IsTenant && room != null && h != null)
            {
                info.Add(Ui.Pair("Boarding House", h.Name));
                info.Add(Ui.Pair("Nearby School", h.NearbySchool));
                info.Add(Ui.Pair("Barangay", h.Barangay));
                info.Add(Ui.Pair("Room", room.RoomNumber + " (" + room.RoomType + ")"));
                info.Add(Ui.Pair("Monthly Rent", Money(room.MonthlyRent)));
                info.Add(Ui.Pair("Checked In", me.CheckInDate));
                info.Add(Ui.Pair("Landlord", db.ContactLine(h.OwnerId)));
                if (h.CaretakerId != 0)
                {
                    info.Add(Ui.Pair("Caretaker", db.ContactLine(h.CaretakerId)));
                }
            }
            else
            {
                info.Add(Ui.Pair("Boarding House", "Not checked in yet"));
            }

            ArrayList bills = db.Bills.ForTenant(me.Id);
            string nextDue = "None";
            double outstanding = 0;
            int overdue = 0;
            foreach (Bill b in bills)
            {
                if (b.IsPaid)
                {
                    continue;
                }
                outstanding = outstanding + db.BillBalance(b);
                if (b.IsOverdue)
                {
                    overdue = overdue + 1;
                }
                if (nextDue == "None" || string.Compare(b.DueDate, nextDue, StringComparison.Ordinal) < 0)
                {
                    nextDue = b.DueDate;
                }
            }

            info.Add(Ui.Pair("Next Due Date", nextDue));
            info.Add(Ui.Pair("Total to Pay", Money(outstanding)));
            info.Add(Ui.Pair("Overdue Bills", Num(overdue)));

            Ui.Title("My Rent Dashboard");
            Ui.ShowCard("My Unit", info);
            DisplayBills(bills, "My Bills");

            ArrayList payments = db.Payments.ForTenant(me.Id);
            DisplayPayments(payments, "My Payment History");
            Ui.Note("Pay your landlord or caretaker in cash or GCash. Once they record it, your receipt appears here.");

            if (payments.Count > 0 && InputHelper.ReadYesNo("View or print a receipt? (y/n): "))
            {
                ShowReceipt(payments);
            }
        }

        private void ComplaintMenu()
        {
            int choice = 0;
            while (choice != 3)
            {
                Ui.Title("Complaint / Maintenance Request");
                choice = Ui.Choose(new string[] { "File a Complaint", "My Complaints", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        FileComplaint();
                    }
                    else if (choice == 2)
                    {
                        DisplayComplaints(db.Complaints.ByReporter(MyId), "My Complaints");
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void FileComplaint()
        {
            UserAccount me = SignedInAs;
            BoardingHouse? h = db.HouseOfRoom(me.RoomId);
            if (!me.IsTenant || h == null)
            {
                Ui.Error("Only tenants who are checked in can file a complaint.");
                return;
            }

            string category = InputHelper.ChooseFrom("Category", Complaint.Categories);
            string details = InputHelper.ReadText("Describe the problem: ");

            Complaint c = db.Complaints.Add(Complaint.KindTenant, me.Id, h.Id, me.RoomId, category, details);
            db.NotifyHouseStaff(h, "New complaint #" + c.Id + " (" + category + ") from " + me.FullName +
                                   ", room " + db.RoomLabel(me.RoomId) + ".");
            Ui.Success("Complaint {0} filed on {1}. Status: {2}", c.Id, c.DateFiled, c.Status);
        }

        private void WriteReview()
        {
            ArrayList stayed = new ArrayList();
            foreach (Reservation r in db.Reservations.ForRenter(MyId))
            {
                if (!r.MeansStayed)
                {
                    continue;
                }
                BoardingHouse? h = db.HouseOfRoom(r.RoomId);
                if (h != null && !stayed.Contains(h))
                {
                    stayed.Add(h);
                }
            }

            if (stayed.Count == 0)
            {
                Ui.Line("You can rate a boarding house after you have stayed there.");
                return;
            }

            Ui.Title("Rate and Review");
            DisplayHousesForRenters(stayed);
            BoardingHouse? chosen = Ui.Pick<BoardingHouse>("Choose a boarding house to review", stayed,
                delegate (BoardingHouse h) { return h.Name + "  (" + h.Barangay + ")"; });
            if (chosen == null)
            {
                return;
            }

            Review? old = db.Reviews.Find(chosen.Id, MyId);
            if (old != null)
            {
                Ui.Note("You already rated this boarding house {0}. Your new review will replace it.", old.Stars);
            }

            int rating = InputHelper.ChooseRating();
            string comment = InputHelper.ReadText("Your Review: ");

            if (old != null)
            {
                old.Rating = rating;
                old.Comment = comment;
                old.DateWritten = DateText.Today();
            }
            else
            {
                db.Reviews.Add(chosen.Id, MyId, rating, comment);
            }

            db.Notify(chosen.OwnerId, SignedInAs.FullName + " rated " + chosen.Name + " " + rating + "/5.");
            Ui.Success("Thank you! Your review is posted.");
        }
    }
}
