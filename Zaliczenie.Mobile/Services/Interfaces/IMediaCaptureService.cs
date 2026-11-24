using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.Services.Interfaces;

public interface IMediaCaptureService
{
    Task<CapturedMedia?> CapturePhotoAsync();
    Task<CapturedMedia?> CaptureVideoAsync();
    void Delete(CapturedMedia media);
}
