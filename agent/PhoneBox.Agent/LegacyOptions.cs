namespace PhoneBox.Agent;

/// <summary>Legacy browser settings. The service remains unavailable until its security boundary is implemented.</summary>
public sealed class LegacyOptions
{
    public bool Enabled { get; set; }
    public int Port { get; set; } = 8767;
    public string Host { get; set; } = "127.0.0.1";
    public string BindAddress { get; set; } = "127.0.0.1";
    public string CertificatePath { get; set; } = "";
}
