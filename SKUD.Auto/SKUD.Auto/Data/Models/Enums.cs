namespace SKUD.Auto.Data.Models
{
    public enum CameraStatus
    {
        Active,
        Inactive,
        Maintenance,
        Error
    }

    public enum AccessType
    {
        Entry,
        Exit,
        Both
    }

    public enum AccessDecision
    {
        Granted,
        Denied,
        Pending,
        Error
    }
}