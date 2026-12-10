namespace Photo.Admin.Backend.Models
{
    public enum PhotoTheme
    {
        Nature,
        Wildlife,
        AerialView
    }

    public enum PhotoStatus
    {
        Pending,
        Selected,
        Rejected
    }

    public enum Gender
    {
        Male,
        Female,
        Other,
        PreferNotToSay,
        NonBinary // offered by the registration form (Male / Female / Non-binary); older values kept for existing records
    }

    public static class UserRoles
    {
        public const string User = "User";
        public const string Admin = "Admin";
        public const string Jury = "Jury";
    }

    public static class JuryPanel
    {
        public const int MinJuryNumber = 1;
        public const int MaxJuryNumber = 3;
        public const int Size = 3;
    }
}
