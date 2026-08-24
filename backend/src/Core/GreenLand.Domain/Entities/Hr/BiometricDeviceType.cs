namespace GreenLand.Domain.Entities.Hr;

/// <summary>The physical capture technology a <see cref="BiometricDevice"/> uses (spec §32, §134).</summary>
public enum BiometricDeviceType
{
    Fingerprint = 1,
    FaceRecognition = 2,
    Rfid = 3,
    Nfc = 4,
    AccessControlTerminal = 5
}
