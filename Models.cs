using System;
using System.Collections;
using System.Globalization;

namespace BoardingHouseFinder2
{
    class UserAccount : IRecord
    {
        public const string StatusActive = "Active";
        public const string StatusPending = "Pending";
        public const string StatusRejected = "Rejected";
        public const string StatusDeactivated = "Deactivated";

        public static readonly string[] Genders = new string[] { "Male", "Female" };

        public int Id { get; private set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public string FullName { get; set; }
        public Role AccountRole { get; private set; }
        public string Gender { get; set; }
        public string ContactNumber { get; set; }
        public string Occupation { get; set; }
        public string EmergencyContact { get; set; }
        public string Status { get; set; }
        public int EmployerId { get; set; }
        public bool CanRecordPayments { get; set; }
        public int RoomId { get; set; }
        public string CheckInDate { get; set; }

        public UserAccount(int id, string username, string password, string fullName, Role role, string gender,
                           string contact, string occupation, string emergency, string status, int employerId,
                           bool canRecordPayments, int roomId, string checkInDate)
        {
            Id = id;
            Username = username;
            Password = password;
            FullName = fullName;
            AccountRole = role;
            Gender = gender;
            ContactNumber = contact;
            Occupation = occupation;
            EmergencyContact = emergency;
            Status = status;
            EmployerId = employerId;
            CanRecordPayments = canRecordPayments;
            RoomId = roomId;
            CheckInDate = checkInDate;
        }

        public bool IsTenant
        {
            get
            {
                return AccountRole == Role.Renter && RoomId != 0;
            }
        }

        public static string RoleName(Role role)
        {
            if (role == Role.Admin)
            {
                return "Admin";
            }
            else if (role == Role.Landlord)
            {
                return "Landlord";
            }
            else if (role == Role.Caretaker)
            {
                return "Caretaker";
            }
            return "Renter";
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, Username, Password, FullName, AccountRole, Gender, ContactNumber, Occupation,
                                    EmergencyContact, Status, EmployerId, CanRecordPayments, RoomId, CheckInDate);
        }
    }

    class BoardingHouse : IRecord
    {
        public const string VerifyPending = "Pending";
        public const string VerifyApproved = "Approved";
        public const string VerifyRejected = "Rejected";

        public static readonly string[] GenderPolicies = new string[] { "Mixed", "Male only", "Female only" };

        public int Id { get; private set; }
        public int OwnerId { get; private set; }
        public int CaretakerId { get; set; }
        public string Name { get; set; }
        public string Barangay { get; set; }
        public string Address { get; set; }
        public string NearbySchool { get; set; }
        public string GenderPolicy { get; set; }
        public string Amenities { get; set; }
        public string Security { get; set; }
        public string Rules { get; set; }
        public string Verification { get; set; }
        public string VerifyNote { get; set; }
        public string DateListed { get; private set; }

        public BoardingHouse(int id, int ownerId, int caretakerId, string name, string barangay, string address,
                             string school, string genderPolicy, string amenities, string security, string rules,
                             string verification, string verifyNote, string dateListed)
        {
            Id = id;
            OwnerId = ownerId;
            CaretakerId = caretakerId;
            Name = name;
            Barangay = barangay;
            Address = address;
            NearbySchool = school;
            GenderPolicy = genderPolicy;
            Amenities = amenities;
            Security = security;
            Rules = rules;
            Verification = verification;
            VerifyNote = verifyNote;
            DateListed = dateListed;
        }

        public bool IsApproved
        {
            get
            {
                return Verification == VerifyApproved;
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, OwnerId, CaretakerId, Name, Barangay, Address, NearbySchool, GenderPolicy,
                                    Amenities, Security, Rules, Verification, VerifyNote, DateListed);
        }
    }

    class Room : IRecord
    {
        public const string TypeBedspace = "Bedspace";
        public const string TypeSingle = "Single";
        public const string TypeShared = "Shared";
        public static readonly string[] Types = new string[] { TypeBedspace, TypeSingle, TypeShared };

        public const string StatusAvailable = "Available";
        public const string StatusOccupied = "Occupied";
        public const string StatusReserved = "Reserved";
        public const string StatusMaintenance = "Under Maintenance";

        public int Id { get; private set; }
        public int HouseId { get; private set; }
        public string RoomNumber { get; set; }
        public string RoomType { get; set; }
        public double MonthlyRent { get; set; }
        public double Downpayment { get; set; }
        public double AdvanceDeposit { get; set; }
        public double SecurityDeposit { get; set; }
        public int Capacity { get; set; }
        public bool UnderMaintenance { get; set; }

        public Room(int id, int houseId, string roomNumber, string roomType, double rent, double downpayment,
                    double advance, double security, int capacity, bool underMaintenance)
        {
            if (rent <= 0 || capacity < 1)
            {
                throw new ArgumentException("A room needs a rent above 0 and a capacity of at least 1.");
            }

            Id = id;
            HouseId = houseId;
            RoomNumber = roomNumber;
            RoomType = roomType;
            MonthlyRent = rent;
            Downpayment = downpayment;
            AdvanceDeposit = advance;
            SecurityDeposit = security;
            Capacity = capacity;
            UnderMaintenance = underMaintenance;
        }

        public double MoveInTotal
        {
            get
            {
                return Downpayment + AdvanceDeposit + SecurityDeposit;
            }
        }

        public double FeeFor(string billType)
        {
            if (billType == Bill.TypeDownpayment)
            {
                return Downpayment;
            }
            else if (billType == Bill.TypeAdvance)
            {
                return AdvanceDeposit;
            }
            else if (billType == Bill.TypeSecurity)
            {
                return SecurityDeposit;
            }
            return MonthlyRent;
        }

        public string WholeRoomPrices { get; set; } = "";

        public bool IsWholeRoomPriced
        {
            get
            {
                return WholeRoomTotals() != null;
            }
        }

        public double[]? WholeRoomTotals()
        {
            string[] parts = WholeRoomPrices.Split(';');
            if (WholeRoomPrices.Trim() == "" || parts.Length != 4)
            {
                return null;
            }

            double[] totals = new double[4];
            for (int i = 0; i < 4; i++)
            {
                if (!double.TryParse(parts[i], System.Globalization.NumberStyles.Float,
                                     System.Globalization.CultureInfo.InvariantCulture, out totals[i]) || totals[i] < 0)
                {
                    return null;
                }
            }
            return totals;
        }

        public double[] CurrentTotals()
        {
            double[]? saved = WholeRoomTotals();
            if (saved != null)
            {
                return saved;
            }
            return new double[] { MonthlyRent * Capacity, Downpayment * Capacity, AdvanceDeposit * Capacity, SecurityDeposit * Capacity };
        }

        public static double ShareOf(double total, int capacity)
        {
            return Math.Round(total / Math.Max(1, capacity), MidpointRounding.AwayFromZero);
        }

        public void SetWholeRoomTotals(double[] totals)
        {
            string text = "";
            for (int i = 0; i < 4; i++)
            {
                text = text + (i > 0 ? ";" : "") + totals[i].ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
            WholeRoomPrices = text;
            ApplyWholeRoomTotals();
        }

        public void ApplyWholeRoomTotals()
        {
            double[]? totals = WholeRoomTotals();
            if (totals == null)
            {
                return;
            }
            MonthlyRent = Math.Max(1, ShareOf(totals[0], Capacity));
            Downpayment = ShareOf(totals[1], Capacity);
            AdvanceDeposit = ShareOf(totals[2], Capacity);
            SecurityDeposit = ShareOf(totals[3], Capacity);
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, HouseId, RoomNumber, RoomType, MonthlyRent, Downpayment, AdvanceDeposit,
                                    SecurityDeposit, Capacity, UnderMaintenance, WholeRoomPrices);
        }
    }

    class Reservation : IRecord
    {
        public const string StatusPending = "Pending";
        public const string StatusApproved = "Approved";
        public const string StatusRejected = "Rejected";
        public const string StatusCancelled = "Cancelled";
        public const string StatusCheckedIn = "Checked In";
        public const string StatusCheckedOut = "Checked Out";

        public int Id { get; private set; }
        public int RenterId { get; private set; }
        public int RoomId { get; private set; }
        public string DateRequested { get; private set; }
        public string MoveInDate { get; private set; }
        public string Note { get; private set; }
        public string Status { get; set; }
        public string Reply { get; set; }
        public string DateDecided { get; set; }

        public Reservation(int id, int renterId, int roomId, string dateRequested, string moveInDate, string note,
                           string status, string reply, string dateDecided)
        {
            Id = id;
            RenterId = renterId;
            RoomId = roomId;
            DateRequested = dateRequested;
            MoveInDate = moveInDate;
            Note = note;
            Status = status;
            Reply = reply;
            DateDecided = dateDecided;
        }

        public bool IsOpen
        {
            get
            {
                return Status == StatusPending || Status == StatusApproved;
            }
        }

        public bool MeansStayed
        {
            get
            {
                return Status == StatusCheckedIn || Status == StatusCheckedOut;
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, RenterId, RoomId, DateRequested, MoveInDate, Note, Status, Reply, DateDecided);
        }
    }

    class Bill : IRecord
    {
        public const string TypeDownpayment = "Downpayment";
        public const string TypeAdvance = "Advance Deposit";
        public const string TypeSecurity = "Security Deposit";
        public const string TypeRent = "Monthly Rent";
        public static readonly string[] MoveInTypes = new string[] { TypeDownpayment, TypeAdvance, TypeSecurity };

        public const string StatusUnpaid = "Unpaid";
        public const string StatusPaid = "Paid";

        public int Id { get; private set; }
        public int TenantId { get; private set; }
        public int RoomId { get; private set; }
        public int HouseId { get; private set; }
        public string BillType { get; private set; }
        public int Month { get; private set; }
        public int Year { get; private set; }
        public double Amount { get; private set; }
        public string DueDate { get; private set; }
        public string Status { get; set; }
        public string DateIssued { get; private set; }

        public Bill(int id, int tenantId, int roomId, int houseId, string billType, int month, int year,
                    double amount, string dueDate, string status, string dateIssued)
        {
            Id = id;
            TenantId = tenantId;
            RoomId = roomId;
            HouseId = houseId;
            BillType = billType;
            Month = month;
            Year = year;
            Amount = amount;
            DueDate = dueDate;
            Status = status;
            DateIssued = dateIssued;
        }

        public bool IsPaid
        {
            get
            {
                return Status == StatusPaid;
            }
        }

        public bool IsOverdue
        {
            get
            {
                return !IsPaid && DateText.IsBeforeToday(DueDate);
            }
        }

        public string PeriodText
        {
            get
            {
                if (BillType == TypeRent)
                {
                    return DateText.MonthName(Month) + " " + Year;
                }
                return "Move-in";
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, TenantId, RoomId, HouseId, BillType, Month, Year, Amount, DueDate, Status, DateIssued);
        }
    }

    class Payment : IRecord
    {
        public const string MethodCash = "Cash";
        public const string MethodGCash = "GCash";
        public static readonly string[] Methods = new string[] { MethodCash, MethodGCash };

        public int Id { get; private set; }
        public string ReceiptNumber { get; private set; }
        public int BillId { get; private set; }
        public int TenantId { get; private set; }
        public int HouseId { get; private set; }
        public double Amount { get; private set; }
        public string Method { get; private set; }
        public string Reference { get; private set; }
        public string DatePaid { get; private set; }
        public int RecordedById { get; private set; }

        public Payment(int id, string receiptNumber, int billId, int tenantId, int houseId, double amount,
                       string method, string reference, string datePaid, int recordedById)
        {
            Id = id;
            ReceiptNumber = receiptNumber;
            BillId = billId;
            TenantId = tenantId;
            HouseId = houseId;
            Amount = amount;
            Method = method;
            Reference = reference;
            DatePaid = datePaid;
            RecordedById = recordedById;
        }

        public int Year
        {
            get
            {
                DateTime date;
                if (DateText.TryRead(DatePaid, out date))
                {
                    return date.Year;
                }
                return 0;
            }
        }

        public int Month
        {
            get
            {
                DateTime date;
                if (DateText.TryRead(DatePaid, out date))
                {
                    return date.Month;
                }
                return 0;
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, ReceiptNumber, BillId, TenantId, HouseId, Amount, Method, Reference, DatePaid, RecordedById);
        }
    }

    class PaymentRequest : IRecord
    {
        public const string StatusWaiting = "Waiting for Confirmation";
        public const string StatusConfirmed = "Confirmed";
        public const string StatusRejected = "Rejected";
        public const string StatusCancelled = "Cancelled";

        public int Id { get; private set; }
        public int BillId { get; private set; }
        public int RenterId { get; private set; }
        public int HouseId { get; private set; }
        public double Amount { get; private set; }
        public string Method { get; private set; }
        public string Reference { get; private set; }
        public string DateSubmitted { get; private set; }
        public string Status { get; set; }
        public string Reply { get; set; }
        public int DecidedById { get; set; }
        public string DateDecided { get; set; }

        public PaymentRequest(int id, int billId, int renterId, int houseId, double amount, string method, string reference,
                              string dateSubmitted, string status, string reply, int decidedById, string dateDecided)
        {
            Id = id;
            BillId = billId;
            RenterId = renterId;
            HouseId = houseId;
            Amount = amount;
            Method = method;
            Reference = reference;
            DateSubmitted = dateSubmitted;
            Status = status;
            Reply = reply;
            DecidedById = decidedById;
            DateDecided = dateDecided;
        }

        public bool IsWaiting
        {
            get
            {
                return Status == StatusWaiting;
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, BillId, RenterId, HouseId, Amount, Method, Reference, DateSubmitted, Status, Reply,
                                    DecidedById, DateDecided);
        }
    }

    class MoveOutRequest : IRecord
    {
        public const string StatusWaiting = "Waiting for Approval";
        public const string StatusApproved = "Approved";
        public const string StatusRejected = "Rejected";
        public const string StatusCancelled = "Cancelled";

        public int Id { get; private set; }
        public int RenterId { get; private set; }
        public int RoomId { get; private set; }
        public int HouseId { get; private set; }
        public string DateRequested { get; private set; }
        public string MoveOutDate { get; private set; }
        public string Reason { get; private set; }
        public string Status { get; set; }
        public string Reply { get; set; }
        public int DecidedById { get; set; }
        public string DateDecided { get; set; }

        public MoveOutRequest(int id, int renterId, int roomId, int houseId, string dateRequested, string moveOutDate,
                              string reason, string status, string reply, int decidedById, string dateDecided)
        {
            Id = id;
            RenterId = renterId;
            RoomId = roomId;
            HouseId = houseId;
            DateRequested = dateRequested;
            MoveOutDate = moveOutDate;
            Reason = reason;
            Status = status;
            Reply = reply;
            DecidedById = decidedById;
            DateDecided = dateDecided;
        }

        public bool IsWaiting
        {
            get
            {
                return Status == StatusWaiting;
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, RenterId, RoomId, HouseId, DateRequested, MoveOutDate, Reason, Status, Reply,
                                    DecidedById, DateDecided);
        }
    }

    class Complaint : IRecord
    {
        public const string KindTenant = "Tenant Complaint";
        public const string KindCaretaker = "Caretaker Report";

        public const string StatusPending = "Pending";
        public const string StatusInProgress = "In Progress";
        public const string StatusFixed = "Fixed";
        public static readonly string[] Statuses = new string[] { StatusPending, StatusInProgress, StatusFixed };

        public static readonly string[] Categories = new string[] { "Plumbing (Tubig)", "Electrical (Ilaw)", "CR / Toilet",
                                                                    "Carpentry", "Appliance", "Cleaning", "Other" };

        public int Id { get; private set; }
        public string Kind { get; private set; }
        public int ReporterId { get; private set; }
        public int HouseId { get; private set; }
        public int RoomId { get; private set; }
        public string Category { get; private set; }
        public string Details { get; private set; }
        public string DateFiled { get; private set; }
        public string Status { get; set; }
        public string Response { get; set; }
        public string DateUpdated { get; set; }

        public Complaint(int id, string kind, int reporterId, int houseId, int roomId, string category, string details,
                         string dateFiled, string status, string response, string dateUpdated)
        {
            Id = id;
            Kind = kind;
            ReporterId = reporterId;
            HouseId = houseId;
            RoomId = roomId;
            Category = category;
            Details = details;
            DateFiled = dateFiled;
            Status = status;
            Response = response;
            DateUpdated = dateUpdated;
        }

        public bool IsOpen
        {
            get
            {
                return Status != StatusFixed;
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, Kind, ReporterId, HouseId, RoomId, Category, Details, DateFiled, Status, Response, DateUpdated);
        }
    }

    class Review : IRecord
    {
        public int Id { get; private set; }
        public int HouseId { get; private set; }
        public int RenterId { get; private set; }
        public int Rating { get; set; }
        public string Comment { get; set; }
        public string DateWritten { get; set; }

        public Review(int id, int houseId, int renterId, int rating, string comment, string dateWritten)
        {
            if (rating < 1 || rating > 5)
            {
                throw new ArgumentException("A rating must be from 1 to 5.");
            }

            Id = id;
            HouseId = houseId;
            RenterId = renterId;
            Rating = rating;
            Comment = comment;
            DateWritten = dateWritten;
        }

        public string Stars
        {
            get
            {
                return Rating + "/5";
            }
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, HouseId, RenterId, Rating, Comment, DateWritten);
        }
    }

    class Message : IRecord
    {
        public int Id { get; private set; }
        public int HouseId { get; private set; }
        public int RenterId { get; private set; }
        public int SenderId { get; private set; }
        public string SentAt { get; private set; }
        public string Text { get; private set; }
        public bool ReadByRenter { get; set; }
        public bool ReadByStaff { get; set; }

        public Message(int id, int houseId, int renterId, int senderId, string sentAt, string text,
                       bool readByRenter, bool readByStaff)
        {
            Id = id;
            HouseId = houseId;
            RenterId = renterId;
            SenderId = senderId;
            SentAt = sentAt;
            Text = text;
            ReadByRenter = readByRenter;
            ReadByStaff = readByStaff;
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, HouseId, RenterId, SenderId, SentAt, Text, ReadByRenter, ReadByStaff);
        }
    }

    class Notification : IRecord
    {
        public int Id { get; private set; }
        public int UserId { get; private set; }
        public string SentAt { get; private set; }
        public string Text { get; private set; }
        public bool IsRead { get; set; }

        public Notification(int id, int userId, string sentAt, string text, bool isRead)
        {
            Id = id;
            UserId = userId;
            SentAt = sentAt;
            Text = text;
            IsRead = isRead;
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, UserId, SentAt, Text, IsRead);
        }
    }

    class ContentItem : IRecord
    {
        public const string KindAnnouncement = "Announcement";
        public const string KindRule = "Rule";
        public const string KindFaq = "FAQ";
        public static readonly string[] Kinds = new string[] { KindAnnouncement, KindRule, KindFaq };

        public int Id { get; private set; }
        public string Kind { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
        public string DatePosted { get; set; }

        public ContentItem(int id, string kind, string title, string body, string datePosted)
        {
            Id = id;
            Kind = kind;
            Title = title;
            Body = body;
            DatePosted = datePosted;
        }

        public static string Heading(string kind)
        {
            if (kind == KindAnnouncement)
            {
                return "Announcements";
            }
            else if (kind == KindRule)
            {
                return "Rules";
            }
            return "Frequently Asked Questions";
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, Kind, Title, Body, DatePosted);
        }
    }

    class ActivityEntry : IRecord
    {
        public int Id { get; private set; }
        public string Username { get; set; }
        public string When { get; private set; }
        public string What { get; private set; }

        public ActivityEntry(int id, string username, string when, string what)
        {
            Id = id;
            Username = username;
            When = when;
            What = what;
        }

        public string ToLine()
        {
            return FileHandler.Join(Id, Username, When, What);
        }
    }
}
