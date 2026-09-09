namespace AuthMan.Contract.Common;

public class ApiStatusCode
{
    public const string SUCCESSFUL = "200";
    public const string BADREQUEST = "400";
}

public static class ApiMessage
{
    public const string SuccessfullyUpdated = "Record updated successfully";
    public const string NotFound = "Record not found";
    public const string UserNotFound = "User not found";
    public const string TryAgainLater = "Something went wrong, please try again later";
}
