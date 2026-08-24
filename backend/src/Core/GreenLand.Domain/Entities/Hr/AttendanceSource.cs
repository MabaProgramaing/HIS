namespace GreenLand.Domain.Entities.Hr;

/// <summary>Where a raw attendance punch originated (spec §32) -- independent of any specific device vendor.</summary>
public enum AttendanceSource
{
    Fingerprint = 1,
    FaceRecognition = 2,
    Rfid = 3,
    Nfc = 4,
    AccessControlTerminal = 5,
    Mobile = 6,
    Web = 7,
    Manual = 8,
    Imported = 9
}
