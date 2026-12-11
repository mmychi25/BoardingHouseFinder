using System;
using System.Collections;
using System.Globalization;
using System.IO;

namespace BoardingHouseFinder2
{
    abstract class DataTable
    {
        protected ArrayList items = new ArrayList();
        private string fileName;
        private int fieldCount;
        private int minFieldCount;
        private bool dataProtected = false;
        private bool startedFresh = false;

        protected DataTable(string fileName, int fieldCount) : this(fileName, fieldCount, fieldCount)
        {
        }

        protected DataTable(string fileName, int fieldCount, int minFieldCount)
        {
            this.fileName = fileName;
            this.fieldCount = fieldCount;
            this.minFieldCount = minFieldCount;
        }

        public string FileName
        {
            get
            {
                return fileName;
            }
        }

        public string FilePath
        {
            get
            {
                return FileHandler.DataPath(fileName);
            }
        }

        public bool StartedFresh
        {
            get
            {
                return startedFresh;
            }
        }

        public int Count
        {
            get
            {
                return items.Count;
            }
        }

        protected abstract IRecord Parse(string[] f);

        protected virtual void LoadSampleData()
        {
        }

        public void Initialize()
        {
            if (!File.Exists(FilePath))
            {
                LoadSampleData();
                startedFresh = true;
                return;
            }

            try
            {
                ArrayList lines = FileHandler.LoadLines(FilePath);
                int skipped = 0;

                foreach (string line in lines)
                {
                    string[]? f = FileHandler.Split(line, fieldCount);
                    for (int count = fieldCount - 1; f == null && count >= minFieldCount; count--)
                    {
                        string[]? older = FileHandler.Split(line, count);
                        if (older != null)
                        {
                            f = new string[fieldCount];
                            for (int i = 0; i < fieldCount; i++)
                            {
                                f[i] = i < older.Length ? older[i] : "";
                            }
                        }
                    }
                    if (f == null)
                    {
                        skipped = skipped + 1;
                        continue;
                    }

                    try
                    {
                        IRecord record = Parse(f);
                        if (FindRecord(record.Id) != null)
                        {
                            skipped = skipped + 1;
                            continue;
                        }
                        items.Add(record);
                    }
                    catch (Exception)
                    {
                        skipped = skipped + 1;
                    }
                }

                if (skipped > 0)
                {
                    Ui.Warn("Skipped {0} damaged line(s) in {1}.", skipped, fileName);
                }
            }
            catch (Exception error)
            {
                dataProtected = true;
                items.Clear();
                Ui.Error("WARNING: {0} could not be read ({1}).", fileName, error.Message);
                Ui.Error("WARNING: saving is refused so your real file is not overwritten.");
                LoadSampleData();
            }
        }

        public bool Save()
        {
            if (dataProtected)
            {
                Ui.Warn("Skipped {0} because the file is protected.", fileName);
                return false;
            }

            ArrayList lines = new ArrayList();
            foreach (IRecord r in items)
            {
                lines.Add(r.ToLine());
            }

            return FileHandler.SaveLines(FilePath, lines);
        }

        public void SaveQuietly()
        {
            if (!dataProtected)
            {
                Save();
            }
        }

        public ArrayList GetAll()
        {
            return new ArrayList(items);
        }

        public void Remove(IRecord record)
        {
            items.Remove(record);
        }

        protected IRecord? FindRecord(int id)
        {
            foreach (IRecord r in items)
            {
                if (r.Id == id)
                {
                    return r;
                }
            }
            return null;
        }

        protected int NextId()
        {
            int next = 1;
            foreach (IRecord r in items)
            {
                if (r.Id >= next)
                {
                    next = r.Id + 1;
                }
            }
            return next;
        }
    }

    class AccountManager : DataTable
    {
        public AccountManager() : base("accounts.txt", 14)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            int roleNumber = Field.Int(f[4]);
            if (roleNumber < 1 || roleNumber > 4)
            {
                throw new FormatException("Unknown role " + roleNumber);
            }

            return new UserAccount(Field.Int(f[0]), f[1], f[2], f[3], (Role)roleNumber, f[5], f[6], f[7], f[8], f[9],
                                   Field.Int(f[10]), Field.Flag(f[11]), Field.Int(f[12]), f[13]);
        }

        public UserAccount? FindById(int id)
        {
            return FindRecord(id) as UserAccount;
        }

        public UserAccount? Login(string username, string password)
        {
            foreach (UserAccount u in items)
            {
                if (string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase) && u.Password == password)
                {
                    return u;
                }
            }
            return null;
        }

        public UserAccount? FindByUsername(string username)
        {
            foreach (UserAccount u in items)
            {
                if (string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase))
                {
                    return u;
                }
            }
            return null;
        }

        public UserAccount Add(string username, string password, string fullName, Role role, string gender,
                               string contact, string occupation, string emergency, string status,
                               int employerId, bool canRecordPayments)
        {
            UserAccount u = new UserAccount(NextId(), username, password, fullName, role, gender, contact, occupation,
                                            emergency, status, employerId, canRecordPayments, 0, "");
            items.Add(u);
            return u;
        }

        public ArrayList WithRole(Role role)
        {
            ArrayList results = new ArrayList();
            foreach (UserAccount u in items)
            {
                if (u.AccountRole == role)
                {
                    results.Add(u);
                }
            }
            return results;
        }

        public ArrayList TenantsOfRoom(int roomId)
        {
            ArrayList results = new ArrayList();
            foreach (UserAccount u in items)
            {
                if (u.AccountRole == Role.Renter && u.RoomId == roomId && roomId != 0)
                {
                    results.Add(u);
                }
            }
            return results;
        }

        public ArrayList CaretakersOf(int landlordId)
        {
            ArrayList results = new ArrayList();
            foreach (UserAccount u in items)
            {
                if (u.AccountRole == Role.Caretaker && u.EmployerId == landlordId)
                {
                    results.Add(u);
                }
            }
            return results;
        }

        protected override void LoadSampleData()
        {
            string stayed = DateText.DaysFromToday(-40);
            items.Add(new UserAccount(1, "admin", "admin123", "Michelle Ann Natad", Role.Admin, "Female", "09171234500", "", "", UserAccount.StatusActive, 0, false, 0, ""));
            items.Add(new UserAccount(2, "landlord1", "land123", "Maria Santos", Role.Landlord, "Female", "09171234501", "", "", UserAccount.StatusActive, 0, false, 0, ""));
            items.Add(new UserAccount(3, "landlord2", "land123", "Jose Reyes", Role.Landlord, "Male", "09171234502", "", "", UserAccount.StatusActive, 0, false, 0, ""));
            items.Add(new UserAccount(4, "landlord3", "land123", "Ana Dela Cruz", Role.Landlord, "Female", "09171234503", "", "", UserAccount.StatusPending, 0, false, 0, ""));
            items.Add(new UserAccount(5, "caretaker1", "care123", "Lito Bacalso", Role.Caretaker, "Male", "09171234504", "", "", UserAccount.StatusActive, 2, true, 0, ""));
            items.Add(new UserAccount(6, "renter1", "rent123", "Carla Mae Uy", Role.Renter, "Female", "09171234505", "Student - UV", "Linda Uy 09171230001", UserAccount.StatusActive, 0, false, 1, stayed));
            items.Add(new UserAccount(7, "renter2", "rent123", "Mark Anthony Lim", Role.Renter, "Male", "09171234506", "Student - CIT", "Peter Lim 09171230002", UserAccount.StatusActive, 0, false, 4, stayed));
            items.Add(new UserAccount(8, "renter3", "rent123", "Jessa Villanueva", Role.Renter, "Female", "09171234507", "Worker - BPO, IT Park", "Rosa Villanueva 09171230003", UserAccount.StatusActive, 0, false, 0, ""));
        }
    }

    class HouseManager : DataTable
    {
        public HouseManager() : base("houses.txt", 14)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new BoardingHouse(Field.Int(f[0]), Field.Int(f[1]), Field.Int(f[2]), f[3], f[4], f[5], f[6], f[7],
                                     f[8], f[9], f[10], f[11], f[12], f[13]);
        }

        public BoardingHouse? FindById(int id)
        {
            return FindRecord(id) as BoardingHouse;
        }

        public BoardingHouse Add(int ownerId, int caretakerId, string name, string barangay, string address, string school,
                                 string genderPolicy, string amenities, string security, string rules)
        {
            BoardingHouse h = new BoardingHouse(NextId(), ownerId, caretakerId, name, barangay, address, school, genderPolicy,
                                                amenities, security, rules, BoardingHouse.VerifyPending, "", DateText.Today());
            items.Add(h);
            return h;
        }

        public ArrayList Approved()
        {
            return WithVerification(BoardingHouse.VerifyApproved);
        }

        public ArrayList WithVerification(string status)
        {
            ArrayList results = new ArrayList();
            foreach (BoardingHouse h in items)
            {
                if (h.Verification == status)
                {
                    results.Add(h);
                }
            }
            return results;
        }

        public ArrayList OwnedBy(int ownerId)
        {
            ArrayList results = new ArrayList();
            foreach (BoardingHouse h in items)
            {
                if (h.OwnerId == ownerId)
                {
                    results.Add(h);
                }
            }
            return results;
        }

        public ArrayList CaredBy(int caretakerId)
        {
            ArrayList results = new ArrayList();
            foreach (BoardingHouse h in items)
            {
                if (h.CaretakerId == caretakerId && caretakerId != 0)
                {
                    results.Add(h);
                }
            }
            return results;
        }

        protected override void LoadSampleData()
        {
            string listed = DateText.DaysFromToday(-60);
            items.Add(new BoardingHouse(1, 2, 5, "Santos Ladies Dormitory", "Lahug", "near the barangay hall", "UV", "Female only",
                                        "WiFi, Kitchen, CR, Laundry", "CCTV, Gated, Curfew 10 PM",
                                        "No visitors after 8 PM. No smoking. Keep the kitchen clean.", BoardingHouse.VerifyApproved, "", listed));
            items.Add(new BoardingHouse(2, 2, 0, "Santos Residences", "Talamban", "along the main road", "USC", "Mixed",
                                        "WiFi, CR, Pets allowed", "Gated, Visitor log book",
                                        "Small pets only. Quiet hours from 10 PM.", BoardingHouse.VerifyApproved, "", listed));
            items.Add(new BoardingHouse(3, 3, 0, "Reyes Boarding House", "Guadalupe", "inside a subdivision", "CIT", "Male only",
                                        "Kitchen, CR", "CCTV, Security guard",
                                        "No alcohol inside. Curfew 11 PM.", BoardingHouse.VerifyApproved, "", listed));
            items.Add(new BoardingHouse(4, 3, 0, "Reyes Annex", "Sambag", "beside a sari-sari store", "CIT", "Mixed",
                                        "WiFi, Kitchen, CR, Aircon", "CCTV",
                                        "No smoking.", BoardingHouse.VerifyPending, "", DateText.Today()));
        }
    }

    class RoomManager : DataTable
    {
        public RoomManager() : base("rooms.txt", 11, 10)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            Room r = new Room(Field.Int(f[0]), Field.Int(f[1]), f[2], f[3], Field.Money(f[4]), Field.Money(f[5]),
                              Field.Money(f[6]), Field.Money(f[7]), Field.Int(f[8]), Field.Flag(f[9]));
            r.WholeRoomPrices = f[10];
            return r;
        }

        public Room? FindById(int id)
        {
            return FindRecord(id) as Room;
        }

        public Room Add(int houseId, string roomNumber, string roomType, double rent, double downpayment,
                        double advance, double security, int capacity)
        {
            Room r = new Room(NextId(), houseId, roomNumber, roomType, rent, downpayment, advance, security, capacity, false);
            items.Add(r);
            return r;
        }

        public ArrayList OfHouse(int houseId)
        {
            ArrayList results = new ArrayList();
            foreach (Room r in items)
            {
                if (r.HouseId == houseId)
                {
                    results.Add(r);
                }
            }
            return results;
        }

        public Room? FindByNumber(int houseId, string roomNumber)
        {
            foreach (Room r in items)
            {
                if (r.HouseId == houseId && string.Equals(r.RoomNumber, roomNumber, StringComparison.OrdinalIgnoreCase))
                {
                    return r;
                }
            }
            return null;
        }

        protected override void LoadSampleData()
        {
            items.Add(new Room(1, 1, "101", Room.TypeBedspace, 2500, 1000, 2500, 2500, 4, false));
            items.Add(new Room(2, 1, "102", Room.TypeSingle, 4500, 2000, 4500, 4500, 1, false));
            items.Add(new Room(3, 2, "A1", Room.TypeShared, 3200, 1000, 3200, 3200, 3, false));
            items.Add(new Room(4, 3, "1", Room.TypeBedspace, 2200, 500, 2200, 0, 6, false));
            items.Add(new Room(5, 3, "2", Room.TypeSingle, 3800, 1500, 3800, 3800, 1, true));
            items.Add(new Room(6, 4, "1", Room.TypeShared, 3000, 1000, 3000, 3000, 2, false));
        }
    }

    class ReservationManager : DataTable
    {
        public ReservationManager() : base("reservations.txt", 9)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new Reservation(Field.Int(f[0]), Field.Int(f[1]), Field.Int(f[2]), f[3], f[4], f[5], f[6], f[7], f[8]);
        }

        public Reservation? FindById(int id)
        {
            return FindRecord(id) as Reservation;
        }

        public Reservation Add(int renterId, int roomId, string moveInDate, string note, string status)
        {
            string decided = "";
            if (status != Reservation.StatusPending)
            {
                decided = DateText.Today();
            }

            Reservation r = new Reservation(NextId(), renterId, roomId, DateText.Today(), moveInDate, note, status, "", decided);
            items.Add(r);
            return r;
        }

        public ArrayList ForRenter(int renterId)
        {
            ArrayList results = new ArrayList();
            foreach (Reservation r in items)
            {
                if (r.RenterId == renterId)
                {
                    results.Add(r);
                }
            }
            return results;
        }

        public ArrayList ForRoom(int roomId)
        {
            ArrayList results = new ArrayList();
            foreach (Reservation r in items)
            {
                if (r.RoomId == roomId)
                {
                    results.Add(r);
                }
            }
            return results;
        }

        public Reservation? OpenFor(int renterId, int roomId)
        {
            foreach (Reservation r in items)
            {
                if (r.RenterId == renterId && r.RoomId == roomId && r.IsOpen)
                {
                    return r;
                }
            }
            return null;
        }

        public Reservation? CurrentStay(int renterId, int roomId)
        {
            foreach (Reservation r in items)
            {
                if (r.RenterId == renterId && r.RoomId == roomId && r.Status == Reservation.StatusCheckedIn)
                {
                    return r;
                }
            }
            return null;
        }

        protected override void LoadSampleData()
        {
            items.Add(new Reservation(1, 6, 1, DateText.DaysFromToday(-45), DateText.DaysFromToday(-40), "I am a UV student.",
                                      Reservation.StatusCheckedIn, "Welcome!", DateText.DaysFromToday(-44)));
            items.Add(new Reservation(2, 7, 4, DateText.DaysFromToday(-45), DateText.DaysFromToday(-40), "Near CIT po ba?",
                                      Reservation.StatusCheckedIn, "Yes, 5 minutes walk.", DateText.DaysFromToday(-44)));
            items.Add(new Reservation(3, 8, 3, DateText.DaysFromToday(-1), DateText.DaysFromToday(10), "I work night shift. Is that okay?",
                                      Reservation.StatusPending, "", ""));
        }
    }

    class BillManager : DataTable
    {
        public BillManager() : base("bills.txt", 11)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new Bill(Field.Int(f[0]), Field.Int(f[1]), Field.Int(f[2]), Field.Int(f[3]), f[4], Field.Int(f[5]),
                            Field.Int(f[6]), Field.Money(f[7]), f[8], f[9], f[10]);
        }

        public Bill? FindById(int id)
        {
            return FindRecord(id) as Bill;
        }

        public Bill Add(int tenantId, int roomId, int houseId, string billType, int month, int year, double amount, string dueDate)
        {
            Bill b = new Bill(NextId(), tenantId, roomId, houseId, billType, month, year, amount, dueDate,
                              Bill.StatusUnpaid, DateText.Today());
            items.Add(b);
            return b;
        }

        public Bill? Find(int tenantId, int roomId, string billType, int month, int year)
        {
            foreach (Bill b in items)
            {
                if (b.TenantId != tenantId || b.RoomId != roomId || b.BillType != billType)
                {
                    continue;
                }
                if (billType == Bill.TypeRent && (b.Month != month || b.Year != year))
                {
                    continue;
                }
                return b;
            }
            return null;
        }

        public ArrayList ForTenant(int tenantId)
        {
            ArrayList results = new ArrayList();
            foreach (Bill b in items)
            {
                if (b.TenantId == tenantId)
                {
                    results.Add(b);
                }
            }
            return results;
        }

        public ArrayList ForRoom(int roomId)
        {
            ArrayList results = new ArrayList();
            foreach (Bill b in items)
            {
                if (b.RoomId == roomId)
                {
                    results.Add(b);
                }
            }
            return results;
        }

        protected override void LoadSampleData()
        {
            DateTime moveIn = DateTime.Now.AddDays(-40);
            DateTime lastMonth = DateTime.Now.AddMonths(-1);
            DateTime thisMonth = DateTime.Now;

            items.Add(new Bill(1, 6, 1, 1, Bill.TypeDownpayment, moveIn.Month, moveIn.Year, 1000, DateText.DaysFromToday(-40), Bill.StatusPaid, DateText.DaysFromToday(-40)));
            items.Add(new Bill(2, 6, 1, 1, Bill.TypeAdvance, moveIn.Month, moveIn.Year, 2500, DateText.DaysFromToday(-40), Bill.StatusPaid, DateText.DaysFromToday(-40)));
            items.Add(new Bill(3, 6, 1, 1, Bill.TypeSecurity, moveIn.Month, moveIn.Year, 2500, DateText.DaysFromToday(-40), Bill.StatusPaid, DateText.DaysFromToday(-40)));
            items.Add(new Bill(4, 6, 1, 1, Bill.TypeRent, thisMonth.Month, thisMonth.Year, 2500, DateText.DaysFromToday(5), Bill.StatusUnpaid, DateText.DaysFromToday(-2)));
            items.Add(new Bill(5, 7, 4, 3, Bill.TypeRent, lastMonth.Month, lastMonth.Year, 2200, DateText.DaysFromToday(-10), Bill.StatusUnpaid, DateText.DaysFromToday(-30)));
        }
    }

    class PaymentManager : DataTable
    {
        public PaymentManager() : base("payments.txt", 10)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new Payment(Field.Int(f[0]), f[1], Field.Int(f[2]), Field.Int(f[3]), Field.Int(f[4]), Field.Money(f[5]),
                               f[6], f[7], f[8], Field.Int(f[9]));
        }

        public Payment? FindById(int id)
        {
            return FindRecord(id) as Payment;
        }

        public Payment Add(int billId, int tenantId, int houseId, double amount, string method, string reference, int recordedById)
        {
            string today = DateText.Today();
            Payment p = new Payment(NextId(), NextReceiptNumber(DateTime.Now), billId, tenantId, houseId, amount,
                                    method, reference, today, recordedById);
            items.Add(p);
            return p;
        }

        private string NextReceiptNumber(DateTime date)
        {
            string prefix = "R-" + date.ToString("yyyyMM", CultureInfo.InvariantCulture) + "-";
            int highest = 0;

            foreach (Payment p in items)
            {
                if (!p.ReceiptNumber.StartsWith(prefix))
                {
                    continue;
                }
                int suffix;
                if (int.TryParse(p.ReceiptNumber.Substring(prefix.Length), out suffix) && suffix > highest)
                {
                    highest = suffix;
                }
            }

            return prefix + (highest + 1).ToString("000", CultureInfo.InvariantCulture);
        }

        public ArrayList ForBill(int billId)
        {
            ArrayList results = new ArrayList();
            foreach (Payment p in items)
            {
                if (p.BillId == billId)
                {
                    results.Add(p);
                }
            }
            return results;
        }

        public ArrayList ForTenant(int tenantId)
        {
            ArrayList results = new ArrayList();
            foreach (Payment p in items)
            {
                if (p.TenantId == tenantId)
                {
                    results.Add(p);
                }
            }
            return results;
        }

        public double TotalFor(ArrayList list)
        {
            double total = 0;
            foreach (Payment p in list)
            {
                total = total + p.Amount;
            }
            return total;
        }

        protected override void LoadSampleData()
        {
            DateTime paid = DateTime.Now.AddDays(-40);
            string prefix = "R-" + paid.ToString("yyyyMM", CultureInfo.InvariantCulture) + "-";
            string date = DateText.DaysFromToday(-40);

            items.Add(new Payment(1, prefix + "001", 1, 6, 1, 1000, Payment.MethodCash, "", date, 2));
            items.Add(new Payment(2, prefix + "002", 2, 6, 1, 2500, Payment.MethodGCash, "1012345678901", date, 2));
            items.Add(new Payment(3, prefix + "003", 3, 6, 1, 2500, Payment.MethodCash, "", date, 5));
        }
    }

    class PaymentRequestManager : DataTable
    {
        public PaymentRequestManager() : base("payment_requests.txt", 12)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new PaymentRequest(Field.Int(f[0]), Field.Int(f[1]), Field.Int(f[2]), Field.Int(f[3]), Field.Money(f[4]),
                                      f[5], f[6], f[7], f[8], f[9], Field.Int(f[10]), f[11]);
        }

        public PaymentRequest Add(int billId, int renterId, int houseId, double amount, string method, string reference)
        {
            PaymentRequest p = new PaymentRequest(NextId(), billId, renterId, houseId, amount, method, reference,
                                                  DateText.Today(), PaymentRequest.StatusWaiting, "", 0, "");
            items.Add(p);
            return p;
        }

        public ArrayList ForRenter(int renterId)
        {
            ArrayList results = new ArrayList();
            foreach (PaymentRequest p in items)
            {
                if (p.RenterId == renterId)
                {
                    results.Add(p);
                }
            }
            return results;
        }

        public ArrayList WaitingForBill(int billId)
        {
            ArrayList results = new ArrayList();
            foreach (PaymentRequest p in items)
            {
                if (p.BillId == billId && p.IsWaiting)
                {
                    results.Add(p);
                }
            }
            return results;
        }

        public double WaitingTotal(int billId)
        {
            double total = 0;
            foreach (PaymentRequest p in WaitingForBill(billId))
            {
                total = total + p.Amount;
            }
            return total;
        }
    }

    class MoveOutRequestManager : DataTable
    {
        public MoveOutRequestManager() : base("move_outs.txt", 11)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new MoveOutRequest(Field.Int(f[0]), Field.Int(f[1]), Field.Int(f[2]), Field.Int(f[3]), f[4], f[5], f[6],
                                      f[7], f[8], Field.Int(f[9]), f[10]);
        }

        public MoveOutRequest Add(int renterId, int roomId, int houseId, string moveOutDate, string reason)
        {
            MoveOutRequest m = new MoveOutRequest(NextId(), renterId, roomId, houseId, DateText.Today(), moveOutDate, reason,
                                                  MoveOutRequest.StatusWaiting, "", 0, "");
            items.Add(m);
            return m;
        }

        public ArrayList ForRenter(int renterId)
        {
            ArrayList results = new ArrayList();
            foreach (MoveOutRequest m in items)
            {
                if (m.RenterId == renterId)
                {
                    results.Add(m);
                }
            }
            return results;
        }

        public MoveOutRequest? WaitingFor(int renterId)
        {
            foreach (MoveOutRequest m in items)
            {
                if (m.RenterId == renterId && m.IsWaiting)
                {
                    return m;
                }
            }
            return null;
        }
    }

    class ComplaintManager : DataTable
    {
        public ComplaintManager() : base("complaints.txt", 11)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new Complaint(Field.Int(f[0]), f[1], Field.Int(f[2]), Field.Int(f[3]), Field.Int(f[4]), f[5], f[6],
                                 f[7], f[8], f[9], f[10]);
        }

        public Complaint? FindById(int id)
        {
            return FindRecord(id) as Complaint;
        }

        public Complaint Add(string kind, int reporterId, int houseId, int roomId, string category, string details)
        {
            Complaint c = new Complaint(NextId(), kind, reporterId, houseId, roomId, category, details, DateText.Today(),
                                        Complaint.StatusPending, "", "");
            items.Add(c);
            return c;
        }

        public ArrayList ByReporter(int reporterId)
        {
            ArrayList results = new ArrayList();
            foreach (Complaint c in items)
            {
                if (c.ReporterId == reporterId)
                {
                    results.Add(c);
                }
            }
            return results;
        }

        protected override void LoadSampleData()
        {
            items.Add(new Complaint(1, Complaint.KindTenant, 6, 1, 1, "Plumbing (Tubig)", "No water in the CR since this morning.",
                                    DateText.DaysFromToday(-2), Complaint.StatusPending, "", ""));
            items.Add(new Complaint(2, Complaint.KindCaretaker, 5, 1, 0, "Electrical (Ilaw)", "Hallway light on the 2nd floor is busted.",
                                    DateText.DaysFromToday(-4), Complaint.StatusInProgress, "Maria Santos: I will buy a new bulb.", DateText.DaysFromToday(-3)));
        }
    }

    class ReviewManager : DataTable
    {
        public ReviewManager() : base("reviews.txt", 6)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new Review(Field.Int(f[0]), Field.Int(f[1]), Field.Int(f[2]), Field.Int(f[3]), f[4], f[5]);
        }

        public Review? FindById(int id)
        {
            return FindRecord(id) as Review;
        }

        public Review Add(int houseId, int renterId, int rating, string comment)
        {
            Review r = new Review(NextId(), houseId, renterId, rating, comment, DateText.Today());
            items.Add(r);
            return r;
        }

        public Review? Find(int houseId, int renterId)
        {
            foreach (Review r in items)
            {
                if (r.HouseId == houseId && r.RenterId == renterId)
                {
                    return r;
                }
            }
            return null;
        }

        public ArrayList ForHouse(int houseId)
        {
            ArrayList results = new ArrayList();
            foreach (Review r in items)
            {
                if (r.HouseId == houseId)
                {
                    results.Add(r);
                }
            }
            return results;
        }

        protected override void LoadSampleData()
        {
            items.Add(new Review(1, 1, 6, 5, "Clean and safe. The caretaker fixes things fast.", DateText.DaysFromToday(-5)));
        }
    }

    class MessageManager : DataTable
    {
        public MessageManager() : base("messages.txt", 8)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new Message(Field.Int(f[0]), Field.Int(f[1]), Field.Int(f[2]), Field.Int(f[3]), f[4], f[5],
                               Field.Flag(f[6]), Field.Flag(f[7]));
        }

        public Message Add(int houseId, int renterId, int senderId, string text, bool fromRenter)
        {
            Message m = new Message(NextId(), houseId, renterId, senderId, DateText.NowText(), text, fromRenter, !fromRenter);
            items.Add(m);
            return m;
        }

        public ArrayList Thread(int houseId, int renterId)
        {
            ArrayList results = new ArrayList();
            foreach (Message m in items)
            {
                if (m.HouseId == houseId && m.RenterId == renterId)
                {
                    results.Add(m);
                }
            }
            return results;
        }

        public ArrayList Conversations()
        {
            ArrayList pairs = new ArrayList();
            foreach (Message m in items)
            {
                bool seen = false;
                foreach (int[] pair in pairs)
                {
                    if (pair[0] == m.HouseId && pair[1] == m.RenterId)
                    {
                        seen = true;
                        break;
                    }
                }
                if (!seen)
                {
                    pairs.Add(new int[] { m.HouseId, m.RenterId });
                }
            }
            return pairs;
        }

        protected override void LoadSampleData()
        {
            string yesterday = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            items.Add(new Message(1, 2, 8, 8, yesterday + " 09:15", "Hi! Is the shared room still available? Are pets allowed?", true, true));
            items.Add(new Message(2, 2, 8, 2, yesterday + " 10:02", "Yes, there are slots left and small pets are allowed.", false, true));
        }
    }

    class NotificationManager : DataTable
    {
        public NotificationManager() : base("notifications.txt", 5)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new Notification(Field.Int(f[0]), Field.Int(f[1]), f[2], f[3], Field.Flag(f[4]));
        }

        public void Add(int userId, string text)
        {
            items.Add(new Notification(NextId(), userId, DateText.NowText(), text, false));
        }

        public ArrayList ForUser(int userId)
        {
            ArrayList results = new ArrayList();
            for (int i = items.Count - 1; i >= 0; i--)
            {
                Notification? n = items[i] as Notification;
                if (n != null && n.UserId == userId)
                {
                    results.Add(n);
                }
            }
            return results;
        }

        public int UnreadCount(int userId)
        {
            int count = 0;
            foreach (Notification n in items)
            {
                if (n.UserId == userId && !n.IsRead)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        public void MarkAllRead(int userId)
        {
            foreach (Notification n in items)
            {
                if (n.UserId == userId)
                {
                    n.IsRead = true;
                }
            }
        }

        protected override void LoadSampleData()
        {
            string now = DateText.NowText();
            items.Add(new Notification(1, 8, now, "Maria Santos replied to your inquiry about Santos Residences.", false));
            items.Add(new Notification(2, 2, now, "New reservation request #3 from Jessa Villanueva for room A1 of Santos Residences.", false));
            items.Add(new Notification(3, 1, now, "New landlord registration: Ana Dela Cruz (landlord3) is waiting for verification.", false));
            items.Add(new Notification(4, 1, now, "New listing 'Reyes Annex' is waiting for verification.", false));
            items.Add(new Notification(5, 6, now, "Rent bill for this month is out. Check My Rent Dashboard.", false));
        }
    }

    class ContentManager : DataTable
    {
        public ContentManager() : base("contents.txt", 5)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new ContentItem(Field.Int(f[0]), f[1], f[2], f[3], f[4]);
        }

        public ContentItem? FindById(int id)
        {
            return FindRecord(id) as ContentItem;
        }

        public ContentItem Add(string kind, string title, string body)
        {
            ContentItem c = new ContentItem(NextId(), kind, title, body, DateText.Today());
            items.Add(c);
            return c;
        }

        public ArrayList OfKind(string kind)
        {
            ArrayList results = new ArrayList();
            foreach (ContentItem c in items)
            {
                if (c.Kind == kind)
                {
                    results.Add(c);
                }
            }
            return results;
        }

        protected override void LoadSampleData()
        {
            string today = DateText.Today();
            items.Add(new ContentItem(1, ContentItem.KindAnnouncement, "Welcome to the Cebu Boarding House Finder",
                                      "Renters can now reserve rooms and chat with landlords directly in the system.", today));
            items.Add(new ContentItem(2, ContentItem.KindRule, "Listing rules",
                                      "Landlords must post true prices, rules and addresses. Fake or scam listings are removed.", today));
            items.Add(new ContentItem(3, ContentItem.KindRule, "Review rules",
                                      "Reviews must be honest and respectful. Rude or fake reviews are deleted by the admin.", today));
            items.Add(new ContentItem(4, ContentItem.KindFaq, "How do I reserve a room?",
                                      "Sign in as a renter, choose Reserve a Room, pick the house and room, then wait for the approval notification.", today));
            items.Add(new ContentItem(5, ContentItem.KindFaq, "How do I pay?",
                                      "Pay your landlord or caretaker in cash or GCash. They record it and your receipt appears in My Rent Dashboard.", today));
        }
    }

    class ActivityLog : DataTable
    {
        public ActivityLog() : base("activity.txt", 4)
        {
        }

        protected override IRecord Parse(string[] f)
        {
            return new ActivityEntry(Field.Int(f[0]), f[1], f[2], f[3]);
        }

        public void Add(string username, string what)
        {
            items.Add(new ActivityEntry(NextId(), username, DateText.NowText(), what));
        }

        public void RenameUser(string oldName, string newName)
        {
            foreach (ActivityEntry e in items)
            {
                if (e.Username == oldName)
                {
                    e.Username = newName;
                }
            }
        }

        public ArrayList Recent(string username, int howMany)
        {
            ArrayList results = new ArrayList();
            for (int i = items.Count - 1; i >= 0 && results.Count < howMany; i--)
            {
                ActivityEntry? e = items[i] as ActivityEntry;
                if (e == null)
                {
                    continue;
                }
                if (username == "" || string.Equals(e.Username, username, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(e);
                }
            }
            return results;
        }
    }
}
