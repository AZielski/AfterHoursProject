using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Dto;

public record ByStatusReportsDto(ReportStatus ReportStatus, int Count);
