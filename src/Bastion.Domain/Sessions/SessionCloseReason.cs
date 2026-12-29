namespace Bastion.Domain.Sessions;

public enum SessionCloseReason
{
    VoluntaryLogout,
    CredentialsChanged,
    Sanction,
    Expired,
}
