namespace Zaliczenie.ApiService.Enums;

public enum ReportServiceResultStatus
{
    NotFound,
    UknownStatus,
    ChangedInMeantime,
    CannotTransition,
    RequiredDescription,
    OK,
    IncorrectMetadataFormat,
    NoMetadata,
    FileIsEmpty,
    UnhandledFileFormat,
    ControlSumDoesNotMatch,
}
