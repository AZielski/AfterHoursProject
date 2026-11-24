using CommunityToolkit.Mvvm.Input;
using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.PageModels
{
    public interface IProjectTaskPageModel
    {
        IAsyncRelayCommand<ProjectTask> NavigateToTaskCommand { get; }
        bool IsBusy { get; }
    }
}
