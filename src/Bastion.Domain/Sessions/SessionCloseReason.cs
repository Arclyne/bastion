namespace Bastion.Domain.Sessions;

public enum SessionCloseReason
{
    VoluntaryLogout,
    RemoteLogout,
    CredentialsChanged,
    AccountDeleted,
    Sanction,
}
