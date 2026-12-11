using System;
using System.Collections;
using System.Globalization;
using System.IO;

namespace BoardingHouseFinder2
{
    class Database
    {
        public readonly AccountManager Accounts = new AccountManager();
        public readonly HouseManager Houses = new HouseManager();
        public readonly RoomManager Rooms = new RoomManager();
        public readonly ReservationManager Reservations = new ReservationManager();
        public readonly BillManager Bills = new BillManager();
        public readonly PaymentManager Payments = new PaymentManager();
        public readonly PaymentRequestManager PaymentRequests = new PaymentRequestManager();
        public readonly MoveOutRequestManager MoveOuts = new MoveOutRequestManager();
        public readonly ComplaintManager Complaints = new ComplaintManager();
        public readonly ReviewManager Reviews = new ReviewManager();
        public readonly MessageManager Messages = new MessageManager();
        public readonly NotificationManager Notifications = new NotificationManager();
        public readonly ContentManager Contents = new ContentManager();
        public readonly ActivityLog Activity = new ActivityLog();

        public bool StopWithoutSaving = false;

        public DataTable[] Tables()
        {
            return new DataTable[] { Accounts, Houses, Rooms, Reservations, Bills, Payments, PaymentRequests, MoveOuts,
                                     Complaints, Reviews, Messages, Notifications, Contents, Activity };
        }

        public void Initialize()
        {
            DataTable[] tables = Tables();
            for (int i = 0; i < tables.Length; i++)
            {
                tables[i].Initialize();
            }

            bool fresh = Accounts.StartedFresh;

            if (fresh)
            {
                Ui.Note("No saved files were found, so the sample records were loaded. The files will be created on exit.");
            }
            else
            {
                Ui.Note("Loaded the saved records from the '{0}' folder.", FileHandler.DataFolder);
            }
        }

        public void SaveAll()
        {
            if (StopWithoutSaving)
            {
                Ui.Warn("Nothing was saved because a backup was just restored.");
                return;
            }

            DataTable[] tables = Tables();
            int saved = 0;
            for (int i = 0; i < tables.Length; i++)
            {
                if (tables[i].Save())
                {
                    saved = saved + 1;
                }
            }

            if (saved == tables.Length)
            {
                Ui.Note("Files saved ({0} of {1}).", saved, tables.Length);
            }
            else
            {
                Ui.Error("Saved {0} file(s), {1} file(s) were NOT saved.", saved, tables.Length - saved);
            }
        }

        public void AutoSave()
        {
            if (StopWithoutSaving)
            {
                return;
            }

            DataTable[] tables = Tables();
            for (int i = 0; i < tables.Length; i++)
            {
                tables[i].SaveQuietly();
            }
        }

        public void Log(string username, string what)
        {
            Activity.Add(username, what);
        }

        public void Notify(int userId, string text)
        {
            if (userId > 0)
            {
                Notifications.Add(userId, text);
            }
        }

        public void NotifyRole(Role role, string text)
        {
            foreach (UserAccount u in Accounts.WithRole(role))
            {
                if (u.Status == UserAccount.StatusActive)
                {
                    Notify(u.Id, text);
                }
            }
        }

        public void NotifyHouseStaff(BoardingHouse h, string text)
        {
            Notify(h.OwnerId, text);
            if (h.CaretakerId != 0)
            {
                Notify(h.CaretakerId, text);
            }
        }

        public void NotifyEveryone(string text)
        {
            foreach (UserAccount u in Accounts.GetAll())
            {
                if (u.Status == UserAccount.StatusActive)
                {
                    Notify(u.Id, text);
                }
            }
        }

        public ArrayList CheckIn(UserAccount renter, Room room, Reservation res)
        {
            ArrayList warnings = new ArrayList();
            renter.RoomId = room.Id;
            renter.CheckInDate = DateText.Today();
            res.Status = Reservation.StatusCheckedIn;
            res.DateDecided = DateText.Today();

            foreach (Reservation other in Reservations.ForRenter(renter.Id))
            {
                if (other != res && other.IsOpen)
                {
                    other.Status = Reservation.StatusCancelled;
                    other.Reply = "Cancelled automatically: checked in to another room.";
                    string refund = CloseReservationFee(other);
                    if (refund != "")
                    {
                        warnings.Add("Reservation " + other.Id + ": " + refund);
                    }
                }
            }

            Notify(renter.Id, "You are now checked in to room " + room.RoomNumber + " of " + HouseName(room.HouseId) + ". Welcome!");
            return warnings;
        }

        public void CheckInPaidReservations()
        {
            foreach (Reservation r in Reservations.GetAll())
            {
                if (r.Status != Reservation.StatusApproved || !ReservationFeePaid(r))
                {
                    continue;
                }

                UserAccount? renter = Accounts.FindById(r.RenterId);
                Room? room = Rooms.FindById(r.RoomId);
                BoardingHouse? h = HouseOfRoom(r.RoomId);
                if (renter == null || room == null || renter.RoomId != 0 || TenantCount(room) >= room.Capacity)
                {
                    continue;
                }

                string place = "room " + room.RoomNumber + " of " + HouseName(room.HouseId);
                ArrayList warnings = CheckIn(renter, room, r);
                Log("system", "Checked in " + renter.Username + " to " + place + " (move-in payments already paid)");
                if (h != null)
                {
                    string text = renter.FullName + " was checked in to " + place + " because all move-in payments for reservation #" +
                                  r.Id + " are paid.";
                    foreach (string w in warnings)
                    {
                        text = text + " " + w;
                    }
                    NotifyHouseStaff(h, text);
                }
            }
        }

        public void IssueMissingReservationFees()
        {
            foreach (Reservation r in Reservations.GetAll())
            {
                if (!r.IsOpen)
                {
                    continue;
                }

                int before = ReservationBills(r).Count;
                ArrayList bills = IssueReservationBills(r);
                if (bills.Count == before)
                {
                    continue;
                }

                BoardingHouse? h = HouseOfRoom(r.RoomId);
                string place = "room " + RoomLabel(r.RoomId) + " of " + HouseName(h == null ? 0 : h.Id);
                string left = TableFormatter.Money(ReservationLeft(r));
                Notify(r.RenterId, "Reservation #" + r.Id + " for " + place + ": please pay the move-in total of " + left +
                                   " (downpayment, advance deposit, security deposit) in Pay a Bill before you move in.");
                if (h != null)
                {
                    NotifyHouseStaff(h, "Move-in bills were added to reservation #" + r.Id + " (" + NameOf(r.RenterId) + ", " + place +
                                        "). " + left + " is left to pay before move-in.");
                }
            }
        }

        public void RemindDueBills()
        {
            foreach (Bill b in Bills.GetAll())
            {
                if (b.IsPaid || BillBalance(b) <= 0)
                {
                    continue;
                }

                string text;
                if (b.IsOverdue)
                {
                    text = "OVERDUE: your " + BillLabel(b.Id) + " bill was due on " + b.DueDate + ". Balance: " +
                           TableFormatter.Money(BillBalance(b)) + ". Please pay your landlord or caretaker.";
                }
                else if (DateText.DaysUntil(b.DueDate) <= 3)
                {
                    text = "Reminder: your " + BillLabel(b.Id) + " bill is due on " + b.DueDate + ". Balance: " +
                           TableFormatter.Money(BillBalance(b)) + ".";
                }
                else
                {
                    continue;
                }

                if (!AlreadyNotified(b.TenantId, b.DueDate, b.IsOverdue, b.Id))
                {
                    Notify(b.TenantId, text);
                }
            }
        }

        private bool AlreadyNotified(int userId, string dueDate, bool overdue, int billId)
        {
            string start = overdue ? "OVERDUE: your " + BillLabel(billId) : "Reminder: your " + BillLabel(billId);
            foreach (Notification n in Notifications.ForUser(userId))
            {
                if (n.Text.StartsWith(start) && n.Text.Contains(dueDate))
                {
                    return true;
                }
            }
            return false;
        }

        public string NameOf(int userId)
        {
            UserAccount? u = Accounts.FindById(userId);
            if (u == null)
            {
                return "(none)";
            }
            return u.FullName;
        }

        public string ContactLine(int userId)
        {
            UserAccount? u = Accounts.FindById(userId);
            if (u == null)
            {
                return "None";
            }
            return u.FullName + " - " + u.ContactNumber;
        }

        public string HouseName(int houseId)
        {
            BoardingHouse? h = Houses.FindById(houseId);
            if (h == null)
            {
                return "(House " + houseId + ")";
            }
            return h.Name;
        }

        public string RoomLabel(int roomId)
        {
            Room? r = Rooms.FindById(roomId);
            if (r == null)
            {
                return "-";
            }
            return r.RoomNumber;
        }

        public BoardingHouse? HouseOfRoom(int roomId)
        {
            Room? r = Rooms.FindById(roomId);
            if (r == null)
            {
                return null;
            }
            return Houses.FindById(r.HouseId);
        }

        public int TenantCount(Room r)
        {
            return Accounts.TenantsOfRoom(r.Id).Count;
        }

        public bool HoldsSlot(Reservation r)
        {
            if (r.Status == Reservation.StatusApproved)
            {
                return true;
            }
            if (r.Status != Reservation.StatusPending)
            {
                return false;
            }
            foreach (Bill b in ReservationBills(r))
            {
                if (b.IsPaid || AmountPaidOn(b) > 0 || PaymentRequests.WaitingForBill(b.Id).Count > 0)
                {
                    return true;
                }
            }
            return false;
        }

        public int HeldSlots(Room r, Reservation? except)
        {
            int count = 0;
            foreach (Reservation res in Reservations.ForRoom(r.Id))
            {
                if (res != except && HoldsSlot(res))
                {
                    count = count + 1;
                }
            }
            return count;
        }

        public int FreeSlots(Room r)
        {
            if (r.UnderMaintenance)
            {
                return 0;
            }
            int left = r.Capacity - TenantCount(r) - HeldSlots(r, null);
            if (left < 0)
            {
                return 0;
            }
            return left;
        }

        public bool SlotAvailableFor(Reservation res)
        {
            Room? room = Rooms.FindById(res.RoomId);
            if (room == null || room.UnderMaintenance)
            {
                return false;
            }

            int ahead = 0;
            foreach (Reservation other in Reservations.ForRoom(room.Id))
            {
                if (other != res && HoldsSlot(other) && (other.Status == Reservation.StatusApproved || other.Id < res.Id))
                {
                    ahead = ahead + 1;
                }
            }
            return room.Capacity - TenantCount(room) - ahead > 0;
        }

        public string RoomStatus(Room r)
        {
            if (r.UnderMaintenance)
            {
                return Room.StatusMaintenance;
            }

            int tenants = TenantCount(r);
            if (tenants >= r.Capacity)
            {
                return Room.StatusOccupied;
            }
            if (tenants + HeldSlots(r, null) >= r.Capacity)
            {
                return Room.StatusReserved;
            }
            return Room.StatusAvailable;
        }

        public ArrayList TenantsOfHouse(int houseId)
        {
            ArrayList results = new ArrayList();
            foreach (Room r in Rooms.OfHouse(houseId))
            {
                foreach (UserAccount u in Accounts.TenantsOfRoom(r.Id))
                {
                    results.Add(u);
                }
            }
            return results;
        }

        public string MinRentText(int houseId)
        {
            double lowest = -1;
            foreach (Room r in Rooms.OfHouse(houseId))
            {
                if (lowest < 0 || r.MonthlyRent < lowest)
                {
                    lowest = r.MonthlyRent;
                }
            }
            if (lowest < 0)
            {
                return "No Rooms Yet";
            }
            return TableFormatter.Money(lowest);
        }

        public int[] BedCount(int houseId)
        {
            int beds = 0;
            int used = 0;
            foreach (Room r in Rooms.OfHouse(houseId))
            {
                beds = beds + r.Capacity;
                used = used + TenantCount(r);
            }
            return new int[] { used, beds };
        }

        public bool GenderAllowed(BoardingHouse h, UserAccount u)
        {
            if (h.GenderPolicy == "Male only")
            {
                return u.Gender == "Male";
            }
            if (h.GenderPolicy == "Female only")
            {
                return u.Gender == "Female";
            }
            return true;
        }

        public string RatingText(int houseId)
        {
            ArrayList list = Reviews.ForHouse(houseId);
            if (list.Count == 0)
            {
                return "No Reviews Yet";
            }

            double total = 0;
            foreach (Review r in list)
            {
                total = total + r.Rating;
            }
            double average = total / list.Count;
            return average.ToString("0.0", CultureInfo.InvariantCulture) + "/5 (" + list.Count + ")";
        }

        public double BillBalance(Bill b)
        {
            if (b.IsPaid)
            {
                return 0;
            }
            double left = b.Amount - Payments.TotalFor(Payments.ForBill(b.Id));
            if (left < 0.005)
            {
                return 0;
            }
            return left;
        }

        public double AmountPaidOn(Bill b)
        {
            return Payments.TotalFor(Payments.ForBill(b.Id));
        }

        public ArrayList ReservationBills(Reservation r)
        {
            ArrayList list = new ArrayList();
            foreach (Bill b in Bills.ForTenant(r.RenterId))
            {
                if (b.RoomId == r.RoomId && Array.IndexOf(Bill.MoveInTypes, b.BillType) >= 0 &&
                    string.Compare(b.DateIssued, r.DateRequested, StringComparison.Ordinal) >= 0)
                {
                    list.Add(b);
                }
            }
            return list;
        }

        public bool IsReservationBill(Reservation r, Bill bill)
        {
            return ReservationBills(r).Contains(bill);
        }

        public ArrayList IssueReservationBills(Reservation r)
        {
            Room? room = Rooms.FindById(r.RoomId);
            ArrayList bills = ReservationBills(r);
            if (room == null)
            {
                return bills;
            }

            string due = DateText.DaysFromToday(3);
            if (string.Compare(r.MoveInDate, due, StringComparison.Ordinal) < 0 && !DateText.IsBeforeToday(r.MoveInDate))
            {
                due = r.MoveInDate;
            }

            DateTime now = DateTime.Now;
            foreach (string type in Bill.MoveInTypes)
            {
                double fee = room.FeeFor(type);
                bool have = false;
                foreach (Bill b in bills)
                {
                    if (b.BillType == type)
                    {
                        have = true;
                    }
                }
                if (fee > 0 && !have)
                {
                    bills.Add(Bills.Add(r.RenterId, room.Id, room.HouseId, type, now.Month, now.Year, fee, due));
                }
            }
            return bills;
        }

        public double ReservationLeft(Reservation r)
        {
            Room? room = Rooms.FindById(r.RoomId);
            if (room == null)
            {
                return 0;
            }

            double left = 0;
            ArrayList bills = ReservationBills(r);
            foreach (string type in Bill.MoveInTypes)
            {
                double fee = room.FeeFor(type);
                if (fee <= 0)
                {
                    continue;
                }
                Bill? found = null;
                foreach (Bill b in bills)
                {
                    if (b.BillType == type)
                    {
                        found = b;
                    }
                }
                left = left + (found == null ? fee : BillBalance(found));
            }
            return left;
        }

        public bool ReservationFeePaid(Reservation r)
        {
            return Rooms.FindById(r.RoomId) != null && ReservationLeft(r) <= 0;
        }

        public string ReservationFeeText(Reservation r)
        {
            Room? room = Rooms.FindById(r.RoomId);
            if (room != null && room.MoveInTotal <= 0)
            {
                return "Not Required";
            }
            ArrayList bills = ReservationBills(r);
            if (bills.Count == 0)
            {
                return "No Bill Yet";
            }
            double left = ReservationLeft(r);
            if (left <= 0)
            {
                return "Paid";
            }
            foreach (Bill b in bills)
            {
                if (PaymentRequests.WaitingForBill(b.Id).Count > 0)
                {
                    return "Sent, Waiting for Confirmation";
                }
            }
            return "Unpaid (" + TableFormatter.Money(left) + " left)";
        }

        public string CloseReservationFee(Reservation r)
        {
            double sent = 0;
            string refs = "";
            double received = 0;

            foreach (Bill b in ReservationBills(r))
            {
                foreach (PaymentRequest p in PaymentRequests.WaitingForBill(b.Id))
                {
                    sent = sent + p.Amount;
                    p.Status = PaymentRequest.StatusCancelled;
                    p.Reply = "Reservation #" + r.Id + " was closed.";
                    p.DateDecided = DateText.Today();
                    string one = p.Method + (p.Reference != "" ? " ref " + p.Reference : "");
                    if (refs.IndexOf(one, StringComparison.Ordinal) < 0)
                    {
                        refs = refs + one + "; ";
                    }
                }

                double paid = AmountPaidOn(b);
                received = received + paid;
                if (!b.IsPaid && paid <= 0)
                {
                    Bills.Remove(b);
                }
            }

            string text = "";
            if (sent > 0)
            {
                text = "The renter sent " + TableFormatter.Money(sent) + " that was not confirmed yet (" + refs.Trim().TrimEnd(';') +
                       "). If you received it, please arrange the refund.";
            }
            if (received > 0)
            {
                text = (text + " The renter already paid " + TableFormatter.Money(received) +
                        " in move-in payments for this reservation. Please arrange the refund.").Trim();
            }
            return text;
        }

        public string BillStatusText(Bill b)
        {
            if (b.IsPaid)
            {
                return "Paid";
            }
            if (b.IsOverdue)
            {
                return "Overdue";
            }
            if (DateText.DaysUntil(b.DueDate) <= 3)
            {
                return "Due Soon";
            }
            return "Unpaid";
        }

        public double TenantBalance(int tenantId)
        {
            double total = 0;
            foreach (Bill b in Bills.ForTenant(tenantId))
            {
                total = total + BillBalance(b);
            }
            return total;
        }

        public string BillLabel(int billId)
        {
            Bill? b = Bills.FindById(billId);
            if (b == null)
            {
                return "(bill " + billId + ")";
            }
            return b.BillType + " (" + b.PeriodText + ")";
        }
    }

    class ReportGenerator
    {
        private Database db;
        private ArrayList houseList;
        private string scopeName;

        public ReportGenerator(Database db, ArrayList houseList, string scopeName)
        {
            this.db = db;
            this.houseList = houseList;
            this.scopeName = scopeName;
        }

        private bool InScope(int houseId)
        {
            foreach (BoardingHouse h in houseList)
            {
                if (h.Id == houseId)
                {
                    return true;
                }
            }
            return false;
        }

        private ArrayList ScopedPayments()
        {
            ArrayList results = new ArrayList();
            foreach (Payment p in db.Payments.GetAll())
            {
                if (InScope(p.HouseId))
                {
                    results.Add(p);
                }
            }
            return results;
        }

        public ReportDoc Income(int year)
        {
            ReportDoc doc = new ReportDoc("Income Report " + year, scopeName);
            ArrayList rows = new ArrayList();
            ArrayList scoped = ScopedPayments();
            double grandCash = 0;
            double grandGCash = 0;
            string[] monthLabels = new string[12];
            double[] monthTotals = new double[12];

            for (int month = 1; month <= 12; month++)
            {
                int count = 0;
                double cash = 0;
                double gcash = 0;
                double rent = 0;
                double moveIn = 0;

                foreach (Payment p in scoped)
                {
                    if (p.Year != year || p.Month != month)
                    {
                        continue;
                    }

                    count = count + 1;
                    if (p.Method == Payment.MethodGCash)
                    {
                        gcash = gcash + p.Amount;
                    }
                    else
                    {
                        cash = cash + p.Amount;
                    }

                    Bill? b = db.Bills.FindById(p.BillId);
                    if (b != null && b.BillType == Bill.TypeRent)
                    {
                        rent = rent + p.Amount;
                    }
                    else
                    {
                        moveIn = moveIn + p.Amount;
                    }
                }

                monthLabels[month - 1] = DateText.MonthName(month).Substring(0, 3);
                monthTotals[month - 1] = cash + gcash;

                if (count == 0)
                {
                    continue;
                }

                grandCash = grandCash + cash;
                grandGCash = grandGCash + gcash;
                rows.Add(new string[] { DateText.MonthName(month), TableFormatter.Num(count), TableFormatter.Money(rent),
                                        TableFormatter.Money(moveIn), TableFormatter.Money(cash), TableFormatter.Money(gcash),
                                        TableFormatter.Money(cash + gcash) });
            }

            doc.AddTable("Monthly Income", new string[] { "Month", "Receipts", "Monthly Rent", "Move-in Fees",
                         "Cash", "GCash", "Total" }, rows);
            if (grandCash + grandGCash > 0)
            {
                doc.AddChart("Income per Month (" + year + ")", monthLabels, monthTotals, "PHP");
            }
            doc.AddNote("Year " + year + " total: " + TableFormatter.Money(grandCash + grandGCash) +
                        "  (Cash " + TableFormatter.Money(grandCash) + ", GCash " + TableFormatter.Money(grandGCash) + ")");

            int unpaid = 0;
            double balance = 0;
            foreach (Bill b in db.Bills.GetAll())
            {
                if (InScope(b.HouseId) && !b.IsPaid)
                {
                    unpaid = unpaid + 1;
                    balance = balance + db.BillBalance(b);
                }
            }
            doc.AddNote("Still unpaid: " + unpaid + " bill(s), " + TableFormatter.Money(balance));
            return doc;
        }

        public ReportDoc Occupancy()
        {
            ReportDoc doc = new ReportDoc("Occupancy Rate Report", scopeName);
            ArrayList rows = new ArrayList();
            int totalRooms = 0;
            int totalSlots = 0;
            int totalUsed = 0;
            ArrayList chartLabels = new ArrayList();
            ArrayList chartRates = new ArrayList();

            foreach (BoardingHouse h in houseList)
            {
                int rooms = 0;
                int maintenance = 0;
                int slots = 0;
                int used = 0;

                foreach (Room r in db.Rooms.OfHouse(h.Id))
                {
                    rooms = rooms + 1;
                    slots = slots + r.Capacity;
                    used = used + db.TenantCount(r);
                    if (r.UnderMaintenance)
                    {
                        maintenance = maintenance + 1;
                    }
                }

                totalRooms = totalRooms + rooms;
                totalSlots = totalSlots + slots;
                totalUsed = totalUsed + used;

                rows.Add(new string[] { TableFormatter.Num(h.Id), h.Name, TableFormatter.Num(rooms), TableFormatter.Num(slots),
                                        TableFormatter.Num(used), TableFormatter.Num(slots - used), TableFormatter.Num(maintenance),
                                        TableFormatter.Percent(used, slots) });

                if (slots > 0)
                {
                    chartLabels.Add(h.Name);
                    chartRates.Add(used * 100.0 / slots);
                }
            }

            doc.AddTable("Occupancy per Boarding House", new string[] { "ID", "Boarding House", "Rooms", "Slots",
                         "Occupied", "Vacant", "Under Repair", "Rate" }, rows);
            doc.AddChart("Occupancy Rate per Boarding House", (string[])chartLabels.ToArray(typeof(string)),
                         (double[])chartRates.ToArray(typeof(double)), "%");
            doc.AddNote("Overall: " + totalUsed + " of " + totalSlots + " slots occupied in " + totalRooms +
                        " room(s) = " + TableFormatter.Percent(totalUsed, totalSlots));
            return doc;
        }

        public ReportDoc PaymentHistory(int year)
        {
            string title = "Payment History (All Years)";
            if (year != 0)
            {
                title = "Payment History " + year;
            }

            ReportDoc doc = new ReportDoc(title, scopeName);
            ArrayList rows = new ArrayList();
            double total = 0;
            ArrayList methods = new ArrayList();
            ArrayList methodTotals = new ArrayList();

            foreach (Payment p in ScopedPayments())
            {
                if (year != 0 && p.Year != year)
                {
                    continue;
                }

                total = total + p.Amount;
                int m = methods.IndexOf(p.Method);
                if (m < 0)
                {
                    methods.Add(p.Method);
                    methodTotals.Add(p.Amount);
                }
                else
                {
                    methodTotals[m] = (double)methodTotals[m]! + p.Amount;
                }
                rows.Add(new string[] { p.ReceiptNumber, p.DatePaid, db.NameOf(p.TenantId), db.HouseName(p.HouseId),
                                        db.BillLabel(p.BillId), p.Method, TableFormatter.Money(p.Amount) });
            }

            doc.AddTable("Payments Received", new string[] { "Receipt No", "Date Paid", "Renter", "Boarding House",
                         "Payment For", "Method", "Amount" }, rows);
            doc.AddChart("Amount Received by Payment Method", (string[])methods.ToArray(typeof(string)),
                         (double[])methodTotals.ToArray(typeof(double)), "PHP");
            doc.AddNote("Total received: " + TableFormatter.Money(total));
            return doc;
        }
    }
}
