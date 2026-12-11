using System;
using System.Collections;
using System.Globalization;
using Spectre.Console;

namespace BoardingHouseFinder2
{
    abstract partial class Menu
    {
        protected ArrayList MyTenants()
        {
            ArrayList list = new ArrayList();
            foreach (UserAccount u in db.Accounts.WithRole(Role.Renter))
            {
                if (u.RoomId == 0)
                {
                    continue;
                }
                BoardingHouse? h = db.HouseOfRoom(u.RoomId);
                if (h != null && CanHandle(h))
                {
                    list.Add(u);
                }
            }
            return list;
        }

        protected UserAccount? AskMyTenant(string verb)
        {
            return Ui.Pick<UserAccount>("Choose a tenant to " + verb, MyTenants(),
                delegate (UserAccount u) { return u.FullName + "  ·  Room " + db.RoomLabel(u.RoomId) + ", " + HouseNameOfRoom(u.RoomId); });
        }

        protected void DisplayTenants(ArrayList list)
        {
            ArrayList rows = new ArrayList();
            foreach (UserAccount u in list)
            {
                rows.Add(new string[] { Num(u.Id), u.FullName, u.Gender, HouseNameOfRoom(u.RoomId), db.RoomLabel(u.RoomId),
                                        u.Occupation, u.ContactNumber, Money(db.TenantBalance(u.Id)) });
            }

            Ui.ShowTable("Tenant List", new string[] { "ID", "Full Name", "Gender", "Boarding House", "Room",
                                                       "School / Workplace", "Contact", "Balance" }, rows);
        }

        protected void ShowTenantProfile(UserAccount u)
        {
            ArrayList info = new ArrayList();
            info.Add(Ui.Pair("Tenant ID", Num(u.Id)));
            info.Add(Ui.Pair("Full Name", u.FullName));
            info.Add(Ui.Pair("Gender", u.Gender));
            info.Add(Ui.Pair("Contact Number", u.ContactNumber));
            info.Add(Ui.Pair("School / Workplace", u.Occupation));
            info.Add(Ui.Pair("Emergency Contact", u.EmergencyContact));
            info.Add(Ui.Pair("Boarding House", HouseNameOfRoom(u.RoomId)));
            info.Add(Ui.Pair("Room", db.RoomLabel(u.RoomId)));
            info.Add(Ui.Pair("Checked In", u.CheckInDate));
            info.Add(Ui.Pair("Balance", Money(db.TenantBalance(u.Id))));

            Ui.ShowCard("Tenant Profile", info);
            DisplayBills(db.Bills.ForTenant(u.Id), "Bills of " + u.FullName);
        }

        protected void TenantManagement()
        {
            int choice = 0;
            while (choice != 8)
            {
                Ui.Title("Tenant Management");
                int waitingMoveOuts = MoveOutRequestsInMyHouses(true).Count;
                if (waitingMoveOuts > 0)
                {
                    Ui.Warn("{0} move-out request(s) are waiting for your approval.", waitingMoveOuts);
                }
                choice = Ui.Choose(new string[] { "View Tenant List", "View Tenant Profile", "Check In (Approved Reservation)",
                                                  "Check In (Walk-in)", "Check Out",
                                                  "Approve Move-out Requests (" + waitingMoveOuts + " waiting)",
                                                  "View All Move-out Requests", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayTenants(MyTenants());
                    }
                    else if (choice == 2)
                    {
                        DisplayTenants(MyTenants());
                        UserAccount? u = AskMyTenant("view");
                        if (u != null)
                        {
                            ShowTenantProfile(u);
                        }
                    }
                    else if (choice == 3)
                    {
                        CheckInFromReservation();
                    }
                    else if (choice == 4)
                    {
                        CheckInWalkIn();
                    }
                    else if (choice == 5)
                    {
                        CheckOutTenant();
                    }
                    else if (choice == 6)
                    {
                        HandleMoveOutRequests();
                    }
                    else if (choice == 7)
                    {
                        DisplayMoveOutRequests(MoveOutRequestsInMyHouses(false), "All Move-out Requests", false);
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void CheckInFromReservation()
        {
            ArrayList approved = ReservationsInMyHouses(Reservation.StatusApproved);
            if (approved.Count == 0)
            {
                Ui.Line("There is no approved reservation waiting for check-in.");
                return;
            }

            DisplayReservations(approved, "Approved Reservations", false);
            Reservation? res = Ui.Pick<Reservation>("Choose a reservation to check in", approved, ReservationLabel);
            if (res == null)
            {
                return;
            }

            if (!db.ReservationFeePaid(res))
            {
                Ui.Warn("{0} still has {1} of the move-in total to pay.", db.NameOf(res.RenterId), Money(db.ReservationLeft(res)));
                RecordMoveInPayment(res);
                return;
            }
            CheckInReservation(res);
        }

        protected bool CheckInReservation(Reservation res)
        {
            UserAccount? renter = db.Accounts.FindById(res.RenterId);
            Room? room = db.Rooms.FindById(res.RoomId);
            if (renter == null || room == null)
            {
                Ui.Error("The renter or the room of this reservation no longer exists.");
                return false;
            }
            if (renter.RoomId != 0)
            {
                Ui.Error("{0} is already checked in to room {1}. Check them out first.", renter.FullName, db.RoomLabel(renter.RoomId));
                return false;
            }
            if (db.TenantCount(room) >= room.Capacity)
            {
                Ui.Error("Room {0} is already full, so {1} could not be checked in.", room.RoomNumber, renter.FullName);
                return false;
            }
            if (!db.ReservationFeePaid(res))
            {
                Ui.Error("{0} cannot move in yet: {1} of the move-in total is still unpaid.", renter.FullName, Money(db.ReservationLeft(res)));
                return false;
            }

            DoCheckIn(renter, room, res);
            return true;
        }

        private void CheckInIfMoveInPaid(Bill bill)
        {
            if (Array.IndexOf(Bill.MoveInTypes, bill.BillType) < 0 || !bill.IsPaid)
            {
                return;
            }

            foreach (Reservation r in db.Reservations.ForRenter(bill.TenantId))
            {
                if (!r.IsOpen || !db.IsReservationBill(r, bill) || !db.ReservationFeePaid(r))
                {
                    continue;
                }

                if (!db.SlotAvailableFor(r))
                {
                    Ui.Error("Reservation #{0} is fully paid, but room {1} has no free slot left. Arrange a refund or another room.",
                             r.Id, db.RoomLabel(r.RoomId));
                    return;
                }

                Ui.Success("The move-in total for reservation #{0} is fully paid. Checking in {1} now.", r.Id, db.NameOf(r.RenterId));
                if (r.Status == Reservation.StatusPending)
                {
                    r.Status = Reservation.StatusApproved;
                    r.DateDecided = DateText.Today();
                    r.Reply = "Approved after the move-in total was paid.";
                    RecordActivity("Approved reservation " + r.Id + " (move-in total paid)");
                }
                CheckInReservation(r);
                return;
            }
        }

        private void CheckInWalkIn()
        {
            DisplayHouses(MyHouses());
            BoardingHouse? h = AskHouse("check in to", true);
            if (h == null)
            {
                return;
            }

            DisplayRooms(db.Rooms.OfHouse(h.Id), "Rooms of " + h.Name);
            Room? room = AskRoom(h, "check in to");
            if (room == null)
            {
                return;
            }
            if (db.FreeSlots(room) <= 0)
            {
                Ui.Error("Room {0} has no free slot ({1}).", room.RoomNumber, db.RoomStatus(room));
                return;
            }

            string username = InputHelper.ReadText("Username of the renter (they must register first): ");
            UserAccount? renter = db.Accounts.FindByUsername(username);
            if (renter == null || renter.AccountRole != Role.Renter || renter.Status != UserAccount.StatusActive)
            {
                Ui.Error("No active renter account has that username.");
                return;
            }
            if (renter.RoomId != 0)
            {
                Ui.Error("{0} is already checked in to another room.", renter.FullName);
                return;
            }
            if (!db.GenderAllowed(h, renter))
            {
                Ui.Error("{0} is {1}, but this boarding house is {2}.", renter.FullName, renter.Gender, h.GenderPolicy);
                return;
            }

            Reservation res = db.Reservations.Add(renter.Id, room.Id, DateText.Today(), "Walk-in", Reservation.StatusApproved);
            if (room.MoveInTotal <= 0)
            {
                CheckInReservation(res);
                return;
            }

            db.IssueReservationBills(res);
            RecordMoveInPayment(res);
            if (res.Status != Reservation.StatusCheckedIn)
            {
                Ui.Note("Walk-in reservation #{0} is saved. {1} is checked in once the move-in total is paid.", res.Id, renter.FullName);
            }
        }

        private void DoCheckIn(UserAccount renter, Room room, Reservation res)
        {
            foreach (string warning in db.CheckIn(renter, room, res))
            {
                Ui.Warn(warning);
            }

            string houseName = db.HouseName(room.HouseId);
            RecordActivity("Checked in " + renter.Username + " to room " + room.RoomNumber + " of " + houseName);
            Ui.Success("{0} is checked in to room {1}! All move-in payments are settled.", renter.FullName, room.RoomNumber);
        }

        protected void CreateMoveInBills(UserAccount tenant, Room room)
        {
            int created = 0;
            DateTime now = DateTime.Now;

            foreach (string type in Bill.MoveInTypes)
            {
                double fee = room.FeeFor(type);
                if (fee <= 0 || db.Bills.Find(tenant.Id, room.Id, type, 0, 0) != null)
                {
                    continue;
                }
                db.Bills.Add(tenant.Id, room.Id, room.HouseId, type, now.Month, now.Year, fee, DateText.Today());
                created = created + 1;
            }

            if (created == 0)
            {
                Ui.Line("No new move-in bill was needed.");
                return;
            }

            db.Notify(tenant.Id, created + " move-in bill(s) were issued for room " + room.RoomNumber + ". Check My Rent Dashboard.");
            RecordActivity("Created " + created + " move-in bill(s) for " + tenant.Username);
            Ui.Success("{0} move-in bill(s) created for {1}.", created, tenant.FullName);
        }

        private void CheckOutTenant()
        {
            DisplayTenants(MyTenants());
            UserAccount? u = AskMyTenant("check out");
            if (u == null)
            {
                return;
            }

            if (!HasNoBalance(u, false))
            {
                return;
            }
            if (!InputHelper.ReadYesNo("Check out " + u.FullName + " from room " + db.RoomLabel(u.RoomId) + "? (y/n): "))
            {
                Ui.Line("Check-out cancelled.");
                return;
            }

            string houseName = HouseNameOfRoom(u.RoomId);
            FinishCheckOut(u, "Checked out by " + SignedInAs.FullName + ".");
            db.Notify(u.Id, "You were checked out of " + houseName + ". You can now rate and review your stay.");
            RecordActivity("Checked out " + u.Username);
            Ui.Success("{0} is checked out. Their bills and receipts stay in the records.", u.FullName);
        }

        protected bool HasNoBalance(UserAccount u, bool forRenter)
        {
            double balance = db.TenantBalance(u.Id);
            if (balance <= 0)
            {
                return true;
            }

            string who = forRenter ? "You still have" : u.FullName + " still has";
            Ui.Error("{0} an unpaid balance of {1}, so moving out is not allowed yet.", who, Money(balance));
            foreach (Bill b in db.Bills.ForTenant(u.Id))
            {
                double left = db.BillBalance(b);
                if (left > 0)
                {
                    Ui.Note("  {0}: {1} left (due {2})", db.BillLabel(b.Id), Money(left), b.DueDate);
                }
            }
            if (forRenter)
            {
                Ui.Note("Pay these in Pay a Bill. Once your landlord or caretaker confirms them, you can ask to move out.");
            }
            else
            {
                Ui.Note("Record the payment in Billing and Payments first, or mark the bill as paid if it was waived.");
            }
            return false;
        }

        private void FinishCheckOut(UserAccount u, string closingNote)
        {
            Reservation? stay = db.Reservations.CurrentStay(u.Id, u.RoomId);
            if (stay != null)
            {
                stay.Status = Reservation.StatusCheckedOut;
            }

            MoveOutRequest? waiting = db.MoveOuts.WaitingFor(u.Id);
            if (waiting != null)
            {
                waiting.Status = MoveOutRequest.StatusApproved;
                waiting.Reply = closingNote;
                waiting.DecidedById = MyId;
                waiting.DateDecided = DateText.Today();
            }

            u.RoomId = 0;
            u.CheckInDate = "";
        }

        protected ArrayList MoveOutRequestsInMyHouses(bool waitingOnly)
        {
            ArrayList list = new ArrayList();
            foreach (MoveOutRequest m in db.MoveOuts.GetAll())
            {
                if (HandlesHouse(m.HouseId) && (!waitingOnly || m.IsWaiting))
                {
                    list.Add(m);
                }
            }
            return list;
        }

        protected void DisplayMoveOutRequests(ArrayList list, string title, bool forRenter)
        {
            ArrayList rows = new ArrayList();
            foreach (MoveOutRequest m in list)
            {
                string who = forRenter ? db.HouseName(m.HouseId) : db.NameOf(m.RenterId);
                rows.Add(new string[] { Num(m.Id), m.DateRequested, who, db.RoomLabel(m.RoomId), m.MoveOutDate,
                                        m.Reason == "" ? "-" : m.Reason, Money(db.TenantBalance(m.RenterId)), m.Status, m.Reply });
            }

            string second = forRenter ? "Boarding House" : "Renter";
            Ui.ShowTable(title, new string[] { "ID", "Date Sent", second, "Room", "Move-out Date", "Reason", "Balance",
                                               "Status", "Reply" }, rows);
        }

        private void HandleMoveOutRequests()
        {
            ArrayList waiting = MoveOutRequestsInMyHouses(true);
            if (waiting.Count == 0)
            {
                Ui.Line("No move-out request is waiting for approval.");
                return;
            }

            DisplayMoveOutRequests(waiting, "Move-out Requests Waiting for Approval", false);
            MoveOutRequest? req = Ui.Pick<MoveOutRequest>("Choose a request", waiting,
                delegate (MoveOutRequest m) { return db.NameOf(m.RenterId) + "  ·  Room " + db.RoomLabel(m.RoomId) +
                                                     "  ·  moving out " + m.MoveOutDate; });
            if (req == null)
            {
                return;
            }

            string[] actions = new string[] { "Approve", "Reject", "Back" };
            string pick = actions[Ui.Select("What do you want to do?", actions) - 1];
            UserAccount? renter = db.Accounts.FindById(req.RenterId);
            string place = "room " + db.RoomLabel(req.RoomId) + " of " + db.HouseName(req.HouseId);

            if (pick == "Approve")
            {
                if (renter == null || renter.RoomId != req.RoomId)
                {
                    req.Status = MoveOutRequest.StatusCancelled;
                    req.Reply = "The renter is no longer in this room.";
                    req.DecidedById = MyId;
                    req.DateDecided = DateText.Today();
                    Ui.Warn("The renter is no longer checked in to this room, so the request was closed.");
                    return;
                }
                if (!HasNoBalance(renter, false))
                {
                    db.Notify(renter.Id, "Your move-out request #" + req.Id + " cannot be approved yet because you still have an unpaid balance of " +
                                         Money(db.TenantBalance(renter.Id)) + ". Please pay it in Pay a Bill.");
                    return;
                }
                if (DateText.DaysUntil(req.MoveOutDate) > 0)
                {
                    Ui.Warn("The renter asked to move out on {0}. Approving now frees the slot today.", req.MoveOutDate);
                }
                if (!InputHelper.ReadYesNo("Approve and check out " + renter.FullName + " from " + place + "? (y/n): "))
                {
                    Ui.Line("Nothing was changed.");
                    return;
                }

                string reply = InputHelper.ReadOptionalText("Message to the Renter (optional): ");
                FinishCheckOut(renter, reply == "" ? "Approved by " + SignedInAs.FullName + "." : reply);
                db.Notify(renter.Id, "Your move-out request #" + req.Id + " for " + place + " was approved. " +
                                     (reply == "" ? "" : reply + " ") + "You can now rate and review your stay.");
                RecordActivity("Approved move-out request " + req.Id + " of " + renter.Username);
                Ui.Success("Move-out approved. {0} is checked out and the slot is free.", renter.FullName);
            }
            else if (pick == "Reject")
            {
                string reason = InputHelper.ReadText("Reason for Rejecting: ");
                req.Status = MoveOutRequest.StatusRejected;
                req.Reply = reason;
                req.DecidedById = MyId;
                req.DateDecided = DateText.Today();
                db.Notify(req.RenterId, "Your move-out request #" + req.Id + " for " + place + " was rejected. Reason: " + reason);
                RecordActivity("Rejected move-out request " + req.Id);
                Ui.Success("Move-out request {0} rejected. The renter was told why.", req.Id);
            }
        }

        protected ArrayList ReservationsInMyHouses(string status)
        {
            ArrayList list = new ArrayList();
            foreach (Reservation r in db.Reservations.GetAll())
            {
                BoardingHouse? h = db.HouseOfRoom(r.RoomId);
                if (h != null && CanHandle(h) && (status == "" || r.Status == status))
                {
                    list.Add(r);
                }
            }
            return list;
        }

        protected void DisplayReservations(ArrayList list, string title, bool forRenter)
        {
            ArrayList rows = new ArrayList();
            foreach (Reservation r in list)
            {
                UserAccount? renter = db.Accounts.FindById(r.RenterId);
                string name = "(Deleted)";
                string gender = "-";
                if (renter != null)
                {
                    name = renter.FullName;
                    gender = renter.Gender;
                }

                string notes = r.Note;
                if (forRenter)
                {
                    notes = r.Reply;
                }

                rows.Add(new string[] { Num(r.Id), name, gender, HouseNameOfRoom(r.RoomId), db.RoomLabel(r.RoomId),
                                        r.MoveInDate, ReservationFeeColumn(r), r.Status, notes });
            }

            string last = "Message";
            if (forRenter)
            {
                last = "Landlord's Reply";
            }
            Ui.ShowTable(title, new string[] { "Res ID", "Renter", "Gender", "Boarding House", "Room",
                                               "Move-in Date", "Move-in Payment", "Status", last }, rows);
        }

        private string ReservationFeeColumn(Reservation r)
        {
            if (r.Status == Reservation.StatusPending)
            {
                return db.ReservationFeeText(r);
            }
            if (r.IsOpen)
            {
                return db.ReservationFeeText(r);
            }
            return db.ReservationBills(r).Count > 0 && db.ReservationFeePaid(r) ? "Paid" : "-";
        }

        protected void ShowReservationDetails(Reservation r, bool forRenter)
        {
            UserAccount? renter = db.Accounts.FindById(r.RenterId);
            Room? room = db.Rooms.FindById(r.RoomId);
            BoardingHouse? h = db.HouseOfRoom(r.RoomId);

            ArrayList info = new ArrayList();
            info.Add(Ui.Pair("Reservation ID", Num(r.Id)));
            info.Add(Ui.Pair("Status", r.Status));
            info.Add(Ui.Pair("Date Requested", r.DateRequested));
            info.Add(Ui.Pair("Preferred Move-in", r.MoveInDate));
            if (r.DateDecided != "")
            {
                info.Add(Ui.Pair("Date Decided", r.DateDecided));
            }

            if (renter != null)
            {
                info.Add(Ui.Pair("Renter", renter.FullName));
                info.Add(Ui.Pair("Gender", renter.Gender));
                info.Add(Ui.Pair("Contact Number", renter.ContactNumber));
                info.Add(Ui.Pair("School / Workplace", renter.Occupation));
                if (!forRenter)
                {
                    info.Add(Ui.Pair("Emergency Contact", renter.EmergencyContact));
                }
            }
            else
            {
                info.Add(Ui.Pair("Renter", "(Deleted)"));
            }

            if (h != null)
            {
                info.Add(Ui.Pair("Boarding House", h.Name));
                info.Add(Ui.Pair("Location", h.Address + ", " + h.Barangay));
                if (forRenter)
                {
                    info.Add(Ui.Pair("Landlord", db.ContactLine(h.OwnerId)));
                    if (h.CaretakerId != 0)
                    {
                        info.Add(Ui.Pair("Caretaker", db.ContactLine(h.CaretakerId)));
                    }
                }
            }

            if (room != null)
            {
                info.Add(Ui.Pair("Room", room.RoomNumber + " (" + room.RoomType + ")"));
                info.Add(Ui.Pair("Free Slots Now", Num(db.FreeSlots(room)) + " of " + Num(room.Capacity)));
                info.Add(Ui.Pair("Monthly Rent", PerPerson(room, room.MonthlyRent)));
                info.Add(Ui.Pair("Downpayment", Money(room.Downpayment)));
                info.Add(Ui.Pair("Advance Deposit", Money(room.AdvanceDeposit)));
                info.Add(Ui.Pair("Security Deposit", Money(room.SecurityDeposit)));
                info.Add(Ui.Pair("Total to Move In", PerPerson(room, room.MoveInTotal)));
            }

            info.Add(Ui.Pair("Move-in Payment Status", db.ReservationFeeText(r)));
            foreach (Bill fee in db.ReservationBills(r))
            {
                if (!fee.IsPaid)
                {
                    info.Add(Ui.Pair("Pay On or Before", fee.DueDate));
                    break;
                }
            }

            info.Add(Ui.Pair("Renter's Message", r.Note == "" ? "-" : r.Note));
            info.Add(Ui.Pair("Landlord's Reply", r.Reply == "" ? "-" : r.Reply));

            Ui.Title("Reservation Details");
            Ui.ShowCard("Reservation #" + r.Id, info);

            if (r.Status == Reservation.StatusPending && !db.ReservationFeePaid(r))
            {
                if (forRenter)
                {
                    Ui.Warn("Pay the move-in total in Pay a Bill (GCash) or in cash to the landlord or caretaker.");
                    Ui.Warn("Once the payment is confirmed, your reservation is approved and you are checked in.");
                }
                else
                {
                    Ui.Warn("This reservation is approved and the renter checked in once the full move-in total is paid.");
                }
            }
        }

        protected ArrayList MyBills()
        {
            ArrayList list = new ArrayList();
            foreach (Bill b in db.Bills.GetAll())
            {
                if (HandlesHouse(b.HouseId))
                {
                    list.Add(b);
                }
            }
            return list;
        }

        protected ArrayList MyPayments()
        {
            ArrayList list = new ArrayList();
            foreach (Payment p in db.Payments.GetAll())
            {
                if (HandlesHouse(p.HouseId))
                {
                    list.Add(p);
                }
            }
            return list;
        }

        protected ArrayList UnpaidOnly(ArrayList bills)
        {
            ArrayList list = new ArrayList();
            foreach (Bill b in bills)
            {
                if (!b.IsPaid)
                {
                    list.Add(b);
                }
            }
            return list;
        }

        protected void DisplayBills(ArrayList list, string title)
        {
            ArrayList rows = new ArrayList();
            foreach (Bill b in list)
            {
                rows.Add(new string[] { Num(b.Id), db.NameOf(b.TenantId), db.HouseName(b.HouseId) + " - " + db.RoomLabel(b.RoomId),
                                        db.BillLabel(b.Id), Money(b.Amount), Money(db.BillBalance(b)), b.DueDate,
                                        db.BillStatusText(b) });
            }

            Ui.ShowTable(title, new string[] { "Bill ID", "Renter", "Boarding House - Room", "Payment For", "Amount",
                                               "Balance", "Due Date", "Status" }, rows);
        }

        protected void DisplayPayments(ArrayList list, string title)
        {
            ArrayList rows = new ArrayList();
            double total = 0;
            foreach (Payment p in list)
            {
                total = total + p.Amount;
                rows.Add(new string[] { p.ReceiptNumber, p.DatePaid, db.NameOf(p.TenantId), db.BillLabel(p.BillId),
                                        p.Method, Money(p.Amount), db.NameOf(p.RecordedById) });
            }

            Ui.ShowTable(title, new string[] { "Receipt No", "Date Paid", "Renter", "Payment For", "Method",
                                               "Amount", "Received By" }, rows);
            Ui.Line("Total paid: {0}", Money(total));
        }

        protected void ShowReceipt(ArrayList allowed)
        {
            string number = InputHelper.ReadText("Enter Receipt No (example R-202611-001): ").ToUpper();
            foreach (Payment p in allowed)
            {
                if (p.ReceiptNumber.ToUpper() == number)
                {
                    ReceiptPrinter.Show(db, p);
                    string path = ReceiptPrinter.Save(db, p);
                    if (path != "")
                    {
                        Ui.Note("Saved to {0}", path);
                    }
                    return;
                }
            }
            Ui.Error("Receipt No not found.");
        }

        protected void BillingMenu(bool isLandlord)
        {
            bool canRecord = isLandlord || SignedInAs.CanRecordPayments;
            int choice = 0;

            while (choice != 9)
            {
                Ui.Title("Billing and Payments");
                if (!canRecord)
                {
                    Ui.Note("Your landlord has not allowed you to record payments, so you can only view the records.");
                }
                int waiting = WaitingPaymentRequests().Count;
                if (waiting > 0)
                {
                    Ui.Warn("{0} payment(s) sent by renters are waiting for your confirmation.", waiting);
                }
                choice = Ui.Choose(new string[] { "View All Bills", "View Unpaid and Overdue Bills", "Generate Monthly Bills",
                                                  "Create Move-in Bills for a Tenant", "Record Payment and Issue Receipt",
                                                  "Confirm Payments Sent by Renters (" + waiting + " waiting)",
                                                  "Mark Bill as Paid / Unpaid", "Payment History and Receipts", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayBills(MyBills(), "All Bills");
                    }
                    else if (choice == 2)
                    {
                        DisplayBills(UnpaidOnly(MyBills()), "Unpaid and Overdue Bills");
                    }
                    else if (choice == 3 || choice == 4)
                    {
                        if (!isLandlord)
                        {
                            Ui.Error("Only the landlord can create bills.");
                        }
                        else if (choice == 3)
                        {
                            GenerateMonthlyBills();
                        }
                        else
                        {
                            DisplayTenants(MyTenants());
                            UserAccount? t = AskMyTenant("bill");
                            Room? room = null;
                            if (t != null)
                            {
                                room = db.Rooms.FindById(t.RoomId);
                            }
                            if (t != null && room != null)
                            {
                                CreateMoveInBills(t, room);
                            }
                        }
                    }
                    else if (choice == 5 || choice == 6 || choice == 7)
                    {
                        if (!canRecord)
                        {
                            Ui.Error("You are not allowed to do this. Ask your landlord for permission.");
                        }
                        else if (choice == 5)
                        {
                            RecordPayment();
                        }
                        else if (choice == 6)
                        {
                            ConfirmRenterPayments();
                        }
                        else
                        {
                            MarkBillPaidOrUnpaid();
                        }
                    }
                    else if (choice == 8)
                    {
                        ArrayList payments = MyPayments();
                        DisplayPayments(payments, "Payment History");
                        if (payments.Count > 0 && InputHelper.ReadYesNo("View or print a receipt? (y/n): "))
                        {
                            ShowReceipt(payments);
                        }
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void GenerateMonthlyBills()
        {
            DisplayHouses(MyHouses());
            BoardingHouse? h = AskHouse("generate monthly bills for", true);
            if (h == null)
            {
                return;
            }

            int month = InputHelper.ChooseMonth();
            int year = InputHelper.ChooseYear();
            int day = InputHelper.ReadInt("Due day of the month (1-28): ", 1, 28);
            string due = new DateTime(year, month, day).ToString(DateText.Format, CultureInfo.InvariantCulture);

            int created = 0;
            int skipped = 0;
            foreach (Room room in db.Rooms.OfHouse(h.Id))
            {
                foreach (UserAccount tenant in db.Accounts.TenantsOfRoom(room.Id))
                {
                    if (db.Bills.Find(tenant.Id, room.Id, Bill.TypeRent, month, year) != null)
                    {
                        skipped = skipped + 1;
                        continue;
                    }

                    Bill b = db.Bills.Add(tenant.Id, room.Id, h.Id, Bill.TypeRent, month, year, room.MonthlyRent, due);
                    db.Notify(tenant.Id, "Your rent bill for " + b.PeriodText + " is " + Money(b.Amount) + ", due on " + due + ".");
                    created = created + 1;
                }
            }

            RecordActivity("Generated " + created + " monthly bill(s) for " + h.Name);
            Ui.Success("{0} monthly bill(s) created for {1} {2}.", created, DateText.MonthName(month), year);
            if (skipped > 0)
            {
                Ui.Note("{0} tenant(s) already had a bill for that month, so they were skipped.", skipped);
            }
        }

        private string BillLabelLine(Bill b)
        {
            return db.NameOf(b.TenantId) + "  ·  " + db.BillLabel(b.Id) + "  ·  balance " + Money(db.BillBalance(b)) +
                   "  ·  " + db.BillStatusText(b);
        }

        private void RecordPayment()
        {
            ArrayList unpaid = UnpaidOnly(MyBills());
            if (unpaid.Count == 0)
            {
                Ui.Line("There is no unpaid bill. Create the bill first.");
                return;
            }

            DisplayBills(unpaid, "Unpaid Bills");
            Bill? bill = Ui.Pick<Bill>("Choose the bill being paid", unpaid, BillLabelLine);
            if (bill == null)
            {
                return;
            }

            RecordPaymentFor(bill);
        }

        protected void RecordPaymentFor(Bill bill)
        {
            double balance = db.BillBalance(bill);
            Ui.Line("Balance of this bill: {0}", Money(balance));
            double amount = InputHelper.ReadAmount("Amount paid: ", false);
            if (amount > balance + 0.005)
            {
                Ui.Error("The amount is more than the balance. Payment not recorded.");
                return;
            }

            string method = InputHelper.ChooseFrom("Payment Method", Payment.Methods);
            string reference = "";
            if (method == Payment.MethodGCash)
            {
                reference = InputHelper.ReadText("GCash Reference No: ");
            }

            SavePayment(bill, amount, method, reference);
        }

        private Payment SavePayment(Bill bill, double amount, string method, string reference)
        {
            Payment p = db.Payments.Add(bill.Id, bill.TenantId, bill.HouseId, amount, method, reference, MyId);
            if (db.BillBalance(bill) <= 0)
            {
                bill.Status = Bill.StatusPaid;
            }

            ReceiptPrinter.Show(db, p);
            string path = ReceiptPrinter.Save(db, p);
            if (path != "")
            {
                Ui.Note("Saved to {0}", path);
            }
            Ui.Success("Payment recorded. Receipt No: {0}", p.ReceiptNumber);

            db.Notify(bill.TenantId, "Payment of " + Money(amount) + " received for " + db.BillLabel(bill.Id) +
                                     ". Your receipt " + p.ReceiptNumber + " is in My Rent Dashboard.");

            BoardingHouse? h = db.Houses.FindById(bill.HouseId);
            string paymentNote = SignedInAs.FullName + " recorded a payment of " + Money(amount) + " from " +
                                 db.NameOf(bill.TenantId) + " (" + p.ReceiptNumber + ").";
            if (h != null && h.OwnerId != MyId)
            {
                db.Notify(h.OwnerId, paymentNote);
            }
            if (h != null && h.CaretakerId != 0 && h.CaretakerId != MyId)
            {
                db.Notify(h.CaretakerId, paymentNote);
            }

            RecordActivity("Recorded payment " + p.ReceiptNumber);
            CheckInIfMoveInPaid(bill);
            return p;
        }

        protected ArrayList WaitingPaymentRequests()
        {
            ArrayList list = new ArrayList();
            foreach (PaymentRequest p in db.PaymentRequests.GetAll())
            {
                if (p.IsWaiting && HandlesHouse(p.HouseId))
                {
                    list.Add(p);
                }
            }
            return list;
        }

        protected void DisplayPaymentRequests(ArrayList list, string title, bool forRenter)
        {
            ArrayList rows = new ArrayList();
            foreach (PaymentRequest p in list)
            {
                string who = db.NameOf(p.RenterId);
                if (forRenter)
                {
                    who = db.HouseName(p.HouseId);
                }
                rows.Add(new string[] { Num(p.Id), p.DateSubmitted, who, db.BillLabel(p.BillId), Money(p.Amount), p.Method,
                                        p.Reference == "" ? "-" : p.Reference, p.Status, p.Reply });
            }

            string second = forRenter ? "Boarding House" : "Renter";
            Ui.ShowTable(title, new string[] { "ID", "Date Sent", second, "Payment For", "Amount", "Method",
                                               "Reference No", "Status", "Reply" }, rows);
        }

        private string PaymentRequestLabel(PaymentRequest p)
        {
            string reference = "";
            if (p.Reference != "")
            {
                reference = " ref " + p.Reference;
            }
            return db.NameOf(p.RenterId) + "  ·  " + db.BillLabel(p.BillId) + "  ·  " + Money(p.Amount) + " " + p.Method +
                   reference + "  ·  sent " + p.DateSubmitted;
        }

        private void ConfirmRenterPayments()
        {
            ArrayList waiting = WaitingPaymentRequests();
            if (waiting.Count == 0)
            {
                Ui.Line("No payment is waiting for confirmation.");
                return;
            }

            DisplayPaymentRequests(waiting, "Payments Waiting for Confirmation", false);
            PaymentRequest? req = Ui.Pick<PaymentRequest>("Choose a payment to check", waiting, PaymentRequestLabel);
            if (req != null)
            {
                DecidePaymentRequest(req);
            }
        }

        private ArrayList SamePayment(PaymentRequest req)
        {
            ArrayList group = new ArrayList();
            group.Add(req);

            Bill? bill = db.Bills.FindById(req.BillId);
            if (bill == null)
            {
                return group;
            }

            foreach (Reservation r in db.Reservations.ForRenter(req.RenterId))
            {
                if (!r.IsOpen || !db.IsReservationBill(r, bill))
                {
                    continue;
                }
                foreach (Bill other in db.ReservationBills(r))
                {
                    foreach (PaymentRequest p in db.PaymentRequests.WaitingForBill(other.Id))
                    {
                        if (p != req && p.Method == req.Method && p.Reference == req.Reference && p.DateSubmitted == req.DateSubmitted)
                        {
                            group.Add(p);
                        }
                    }
                }
                break;
            }
            return group;
        }

        protected void DecidePaymentRequest(PaymentRequest req)
        {
            ArrayList group = SamePayment(req);
            bool billMissing = false;
            double total = 0;

            ArrayList info = new ArrayList();
            info.Add(Ui.Pair("Renter", db.ContactLine(req.RenterId)));
            foreach (PaymentRequest p in group)
            {
                Bill? b = db.Bills.FindById(p.BillId);
                if (b == null)
                {
                    billMissing = true;
                }
                total = total + p.Amount;
                info.Add(Ui.Pair("Payment For", db.BillLabel(p.BillId) + "  ·  " + Money(p.Amount) +
                                                (b == null ? "" : " (balance " + Money(db.BillBalance(b)) + ")")));
            }
            info.Add(Ui.Pair("Total Sent", Money(total)));
            info.Add(Ui.Pair("Method", req.Method));
            if (req.Reference != "")
            {
                info.Add(Ui.Pair("GCash Reference No", req.Reference));
            }
            info.Add(Ui.Pair("Date Sent", req.DateSubmitted));
            Ui.ShowCard("Payment from Renter #" + req.Id, info);

            if (billMissing)
            {
                Ui.Error("A bill of this payment no longer exists, so it can only be rejected.");
            }
            else if (req.Method == Payment.MethodGCash)
            {
                Ui.Note("Check your GCash history for this reference number and the total of {0} before confirming.", Money(total));
            }

            bool roomFull = false;
            Bill? firstBill = db.Bills.FindById(req.BillId);
            if (firstBill != null)
            {
                foreach (Reservation r in db.Reservations.ForRenter(req.RenterId))
                {
                    if (r.IsOpen && db.IsReservationBill(r, firstBill) && !db.SlotAvailableFor(r))
                    {
                        roomFull = true;
                        Ui.Error("Room {0} has no free slot left, so this move-in payment cannot be confirmed.", db.RoomLabel(r.RoomId));
                        Ui.Note("Reject it so the renter is told. If you already received the money, arrange the refund.");
                    }
                }
            }

            string[] options = billMissing || roomFull ? new string[] { "Reject", "Back" }
                                                       : new string[] { "Confirm (money received)", "Reject", "Back" };
            string pick = options[Ui.Select("What do you want to do?", options) - 1];

            if (pick == "Confirm (money received)" && !billMissing && !roomFull)
            {
                foreach (PaymentRequest p in group)
                {
                    Bill b = db.Bills.FindById(p.BillId)!;
                    if (p.Amount > db.BillBalance(b) + 0.005)
                    {
                        Ui.Error("{0} ({1}) is more than the balance of {2} ({3}). Reject it and ask the renter to send the right amount.",
                                 Money(p.Amount), db.BillLabel(p.BillId), db.BillLabel(p.BillId), Money(db.BillBalance(b)));
                        return;
                    }
                }

                foreach (PaymentRequest p in group)
                {
                    p.Status = PaymentRequest.StatusConfirmed;
                    p.DecidedById = MyId;
                    p.DateDecided = DateText.Today();
                    Payment saved = SavePayment(db.Bills.FindById(p.BillId)!, p.Amount, p.Method, p.Reference);
                    p.Reply = "Receipt " + saved.ReceiptNumber;
                    RecordActivity("Confirmed renter payment #" + p.Id);
                }
            }
            else if (pick == "Reject")
            {
                string reason = InputHelper.ReadText("Reason (example: reference number not found): ");
                foreach (PaymentRequest p in group)
                {
                    p.Status = PaymentRequest.StatusRejected;
                    p.Reply = reason;
                    p.DecidedById = MyId;
                    p.DateDecided = DateText.Today();
                    RecordActivity("Rejected renter payment #" + p.Id);
                }
                db.Notify(req.RenterId, "Your payment of " + Money(total) + " (" + req.Method +
                                        (req.Reference == "" ? "" : ", ref " + req.Reference) + ") was not confirmed. Reason: " + reason);
                Ui.Success("Payment rejected. The renter was told why.");
            }
        }

        protected void RecordMoveInPayment(Reservation res)
        {
            if (!db.SlotAvailableFor(res))
            {
                Ui.Error("Room {0} has no free slot left, so no move-in payment can be taken for reservation #{1}.",
                         db.RoomLabel(res.RoomId), res.Id);
                Ui.Note("Reject or cancel the reservation instead, and do not accept the money.");
                return;
            }

            ArrayList unpaid = new ArrayList();
            double total = 0;
            foreach (Bill b in db.IssueReservationBills(res))
            {
                if (db.BillBalance(b) > 0)
                {
                    unpaid.Add(b);
                    total = total + db.BillBalance(b);
                }
            }
            if (unpaid.Count == 0)
            {
                CheckInReservation(res);
                return;
            }

            ArrayList info = new ArrayList();
            foreach (Bill b in unpaid)
            {
                info.Add(Ui.Pair(b.BillType, Money(db.BillBalance(b))));
            }
            info.Add(Ui.Pair("Total to Receive", Money(total)));
            Ui.ShowCard("Move-in Payment of " + db.NameOf(res.RenterId), info);

            if (!InputHelper.ReadYesNo("Did you receive the full " + Money(total) + "? (y/n): "))
            {
                Ui.Line("Nothing was recorded. The renter moves in once the full move-in total is paid.");
                return;
            }

            string method = InputHelper.ChooseFrom("Payment Method", Payment.Methods);
            string reference = "";
            if (method == Payment.MethodGCash)
            {
                reference = InputHelper.ReadText("GCash Reference No: ");
            }

            foreach (Bill b in unpaid)
            {
                SavePayment(b, db.BillBalance(b), method, reference);
            }
        }

        private void MarkBillPaidOrUnpaid()
        {
            ArrayList bills = MyBills();
            DisplayBills(bills, "All Bills");
            Bill? bill = Ui.Pick<Bill>("Choose a bill", bills, BillLabelLine);
            if (bill == null)
            {
                return;
            }

            if (bill.IsPaid)
            {
                if (InputHelper.ReadYesNo("This bill is Paid. Mark it as Unpaid again? (y/n): "))
                {
                    bill.Status = Bill.StatusUnpaid;
                    RecordActivity("Marked bill " + bill.Id + " as unpaid");
                    Ui.Success("Bill {0} is now Unpaid. Balance: {1}", bill.Id, Money(db.BillBalance(bill)));
                }
                return;
            }

            Ui.Warn("Marking a bill as Paid does not create a receipt and does not count as income.");
            Ui.Warn("Use Record Payment and Issue Receipt when money was actually received.");
            if (InputHelper.ReadYesNo("Mark this bill as Paid anyway (example: waived)? (y/n): "))
            {
                bill.Status = Bill.StatusPaid;
                db.Notify(bill.TenantId, "Your bill for " + db.BillLabel(bill.Id) + " was marked as paid.");
                RecordActivity("Marked bill " + bill.Id + " as paid");
                Ui.Success("Bill {0} is now Paid.", bill.Id);
            }
        }

        protected ArrayList ComplaintsInMyHouses(bool includeCaretakerReports, bool openOnly)
        {
            ArrayList list = new ArrayList();
            foreach (Complaint c in db.Complaints.GetAll())
            {
                if (!HandlesHouse(c.HouseId))
                {
                    continue;
                }
                if (!includeCaretakerReports && c.Kind == Complaint.KindCaretaker)
                {
                    continue;
                }
                if (openOnly && !c.IsOpen)
                {
                    continue;
                }
                list.Add(c);
            }
            return list;
        }

        protected void DisplayComplaints(ArrayList list, string title)
        {
            ArrayList rows = new ArrayList();
            foreach (Complaint c in list)
            {
                string place = db.HouseName(c.HouseId);
                if (c.RoomId != 0)
                {
                    place = place + " - " + db.RoomLabel(c.RoomId);
                }

                rows.Add(new string[] { Num(c.Id), db.NameOf(c.ReporterId), place, c.Category, c.Details, c.DateFiled,
                                        c.Status, c.Response });
            }

            Ui.ShowTable(title, new string[] { "ID", "Filed By", "Boarding House - Room", "Category", "Details",
                                               "Date Filed", "Status", "Response" }, rows);
        }

        protected void ComplaintsMenu(bool includeCaretakerReports)
        {
            int choice = 0;
            while (choice != 4)
            {
                Ui.Title("Complaint Management");
                Ui.Line("Complaints still open: {0}", ComplaintsInMyHouses(includeCaretakerReports, true).Count);
                choice = Ui.Choose(new string[] { "View Open Complaints", "View All Complaints",
                                                  "Respond and Update Status", "Back" });
                try
                {
                    if (choice == 1)
                    {
                        DisplayComplaints(ComplaintsInMyHouses(includeCaretakerReports, true), "Open Complaints");
                    }
                    else if (choice == 2)
                    {
                        DisplayComplaints(ComplaintsInMyHouses(includeCaretakerReports, false), "All Complaints");
                    }
                    else if (choice == 3)
                    {
                        RespondToComplaint(ComplaintsInMyHouses(includeCaretakerReports, false));
                    }
                }
                catch (InputCancelledException)
                {
                    Ui.Warn("Cancelled. Back to the menu.");
                }
            }
        }

        private void RespondToComplaint(ArrayList list)
        {
            DisplayComplaints(list, "All Complaints");
            Complaint? found = Ui.Pick<Complaint>("Choose a complaint to update", list,
                delegate (Complaint c) { return db.HouseName(c.HouseId) + "  ·  " + c.Category + "  ·  \"" + Shorten(c.Details, 40) +
                                                "\"  ·  " + c.Status; });
            if (found == null)
            {
                return;
            }

            string status = InputHelper.ChooseFrom("Status", Complaint.Statuses);
            string reply = InputHelper.ReadOptionalText("Your Reply (Enter keeps the old reply): ");

            found.Status = status;
            found.DateUpdated = DateText.Today();
            if (reply != "")
            {
                found.Response = SignedInAs.FullName + ": " + reply;
            }

            string message = "Your complaint #" + found.Id + " (" + found.Category + ") is now " + status + ".";
            if (reply != "")
            {
                message = message + " Reply: " + reply;
            }
            db.Notify(found.ReporterId, message);

            BoardingHouse? h = db.Houses.FindById(found.HouseId);
            if (h != null && h.OwnerId != MyId && h.OwnerId != found.ReporterId)
            {
                db.Notify(h.OwnerId, SignedInAs.FullName + " updated complaint #" + found.Id + " to " + status + ".");
            }

            RecordActivity("Updated complaint " + found.Id + " to " + status);
            Ui.Success("Complaint {0} is now {1}.", found.Id, status);
        }

        protected void OpenConversation(int houseId, int renterId, bool asRenter)
        {
            while (true)
            {
                ArrayList rows = new ArrayList();
                foreach (Message m in db.Messages.Thread(houseId, renterId))
                {
                    rows.Add(new string[] { m.SentAt, db.NameOf(m.SenderId), m.Text });
                    if (asRenter)
                    {
                        m.ReadByRenter = true;
                    }
                    else
                    {
                        m.ReadByStaff = true;
                    }
                }

                Ui.ShowTable("Conversation: " + db.NameOf(renterId) + " and " + db.HouseName(houseId),
                             new string[] { "Date and Time", "From", "Message" }, rows);

                string text = InputHelper.ReadOptionalText("Type a message (Enter to go back): ");
                if (text == "")
                {
                    return;
                }

                db.Messages.Add(houseId, renterId, MyId, text, asRenter);

                BoardingHouse? h = db.Houses.FindById(houseId);
                if (asRenter)
                {
                    if (h != null)
                    {
                        db.NotifyHouseStaff(h, "New inquiry from " + SignedInAs.FullName + " about " + h.Name + ".");
                    }
                }
                else
                {
                    db.Notify(renterId, SignedInAs.FullName + " replied to your inquiry about " + db.HouseName(houseId) + ".");
                }
                RecordActivity("Sent a message about " + db.HouseName(houseId));
            }
        }

        protected int UnreadInquiries()
        {
            int count = 0;
            foreach (Message m in db.Messages.GetAll())
            {
                if (!m.ReadByStaff && HandlesHouse(m.HouseId))
                {
                    count = count + 1;
                }
            }
            return count;
        }

        protected void StaffInbox()
        {
            while (true)
            {
                ArrayList mine = new ArrayList();
                foreach (int[] pair in db.Messages.Conversations())
                {
                    if (HandlesHouse(pair[0]))
                    {
                        mine.Add(pair);
                    }
                }

                if (mine.Count == 0)
                {
                    Ui.Line("There are no inquiries yet.");
                    return;
                }

                ArrayList rows = new ArrayList();
                int number = 0;
                foreach (int[] pair in mine)
                {
                    number = number + 1;
                    int unread = 0;
                    string last = "";
                    foreach (Message m in db.Messages.Thread(pair[0], pair[1]))
                    {
                        last = m.SentAt;
                        if (!m.ReadByStaff)
                        {
                            unread = unread + 1;
                        }
                    }
                    rows.Add(new string[] { Num(number), db.NameOf(pair[1]), db.HouseName(pair[0]), last, Num(unread) });
                }

                Ui.Title("Chat / Inquiries");
                Ui.ShowTable("Inquiries", new string[] { "No", "Renter / Tenant", "Boarding House", "Last Message", "Unread" }, rows);
                string[] options = new string[mine.Count + 1];
                for (int i = 0; i < rows.Count; i++)
                {
                    string[] row = (string[])rows[i]!;
                    options[i] = row[1] + "  ·  " + row[2] + "  ·  " + row[4] + " unread";
                }
                options[mine.Count] = "Back";

                int pick = Ui.Select("Choose a conversation to open", options);
                if (pick == options.Length)
                {
                    return;
                }

                int[] chosen = (int[])mine[pick - 1]!;
                OpenConversation(chosen[0], chosen[1], false);
            }
        }

        protected void ShowDashboard(bool showMoney)
        {
            ArrayList houses = MyHouses();
            int rooms = 0;
            int occupiedRooms = 0;
            int vacantRooms = 0;
            int maintenance = 0;
            int slots = 0;
            int usedSlots = 0;
            ArrayList rows = new ArrayList();

            foreach (BoardingHouse h in houses)
            {
                int houseRooms = 0;
                int houseSlots = 0;
                int houseUsed = 0;

                foreach (Room r in db.Rooms.OfHouse(h.Id))
                {
                    int tenants = db.TenantCount(r);
                    string status = db.RoomStatus(r);
                    houseRooms = houseRooms + 1;
                    houseSlots = houseSlots + r.Capacity;
                    houseUsed = houseUsed + tenants;

                    if (status == Room.StatusMaintenance)
                    {
                        maintenance = maintenance + 1;
                    }
                    else if (status == Room.StatusOccupied)
                    {
                        occupiedRooms = occupiedRooms + 1;
                    }
                    else if (tenants == 0)
                    {
                        vacantRooms = vacantRooms + 1;
                    }
                }

                rooms = rooms + houseRooms;
                slots = slots + houseSlots;
                usedSlots = usedSlots + houseUsed;
                rows.Add(new string[] { Num(h.Id), h.Name, h.NearbySchool, Num(houseRooms), houseUsed + "/" + houseSlots,
                                        TableFormatter.Percent(houseUsed, houseSlots), h.Verification });
            }

            int dueCount = 0;
            int overdue = 0;
            double dueTotal = 0;
            foreach (Bill b in UnpaidOnly(MyBills()))
            {
                dueCount = dueCount + 1;
                dueTotal = dueTotal + db.BillBalance(b);
                if (b.IsOverdue)
                {
                    overdue = overdue + 1;
                }
            }

            ArrayList info = new ArrayList();
            info.Add(Ui.Pair("Boarding Houses", Num(houses.Count)));
            info.Add(Ui.Pair("Total Rooms", Num(rooms)));
            info.Add(Ui.Pair("Fully Occupied Rooms", Num(occupiedRooms)));
            info.Add(Ui.Pair("Vacant Rooms", Num(vacantRooms)));
            info.Add(Ui.Pair("Under Maintenance", Num(maintenance)));
            info.Add(Ui.Pair("Slots Used", usedSlots + " of " + slots + " (" + TableFormatter.Percent(usedSlots, slots) + ")"));
            info.Add(Ui.Pair("Due Payments", dueCount + " bill(s), " + Money(dueTotal) + " (" + overdue + " overdue)"));
            info.Add(Ui.Pair("Pending Reservations", Num(ReservationsInMyHouses(Reservation.StatusPending).Count)));
            info.Add(Ui.Pair("Payments to Confirm", Num(WaitingPaymentRequests().Count)));
            info.Add(Ui.Pair("Move-out Requests", Num(MoveOutRequestsInMyHouses(true).Count)));
            info.Add(Ui.Pair("Open Complaints", Num(ComplaintsInMyHouses(true, true).Count)));
            info.Add(Ui.Pair("Unread Inquiries", Num(UnreadInquiries())));

            if (showMoney)
            {
                double thisMonth = 0;
                double thisYear = 0;
                DateTime now = DateTime.Now;
                foreach (Payment p in MyPayments())
                {
                    if (p.Year == now.Year)
                    {
                        thisYear = thisYear + p.Amount;
                        if (p.Month == now.Month)
                        {
                            thisMonth = thisMonth + p.Amount;
                        }
                    }
                }
                info.Add(Ui.Pair("Income This Month", Money(thisMonth)));
                info.Add(Ui.Pair("Income This Year", Money(thisYear)));
            }

            Ui.Title("Dashboard");
            Ui.ShowCard("Summary", info);
            Ui.ShowTable("Per Boarding House", new string[] { "ID", "Boarding House", "Nearby School", "Rooms",
                                                              "Slots Used", "Occupancy", "Verification" }, rows);
            ShowOccupancyCharts(houses);
        }

        protected void ShowOccupancyCharts(ArrayList houses)
        {
            int full = 0;
            int partly = 0;
            int empty = 0;
            int maintenance = 0;
            ArrayList names = new ArrayList();
            ArrayList rates = new ArrayList();

            foreach (BoardingHouse h in houses)
            {
                int slots = 0;
                int used = 0;
                foreach (Room r in db.Rooms.OfHouse(h.Id))
                {
                    int tenants = db.TenantCount(r);
                    string status = db.RoomStatus(r);
                    slots = slots + r.Capacity;
                    used = used + tenants;

                    if (status == Room.StatusMaintenance)
                    {
                        maintenance = maintenance + 1;
                    }
                    else if (status == Room.StatusOccupied)
                    {
                        full = full + 1;
                    }
                    else if (tenants == 0)
                    {
                        empty = empty + 1;
                    }
                    else
                    {
                        partly = partly + 1;
                    }
                }

                if (slots > 0)
                {
                    names.Add(h.Name);
                    rates.Add(used * 100.0 / slots);
                }
            }

            Ui.ShowBreakdown("Rooms by Status",
                new string[] { "Full", "Has Free Slots", "Empty", "Under Maintenance" },
                new double[] { full, partly, empty, maintenance },
                new Color[] { Theme.BadColor, Theme.WarnColor, Theme.GoodColor, Theme.MutedColor });

            Ui.ShowBarChart("Occupancy Rate per Boarding House", (string[])names.ToArray(typeof(string)),
                            (double[])rates.ToArray(typeof(double)), "%");
        }
    }
}
