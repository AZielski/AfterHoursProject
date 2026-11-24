using Zaliczenie.Mobile.Models;
#if WINDOWS
using Zaliczenie.Mobile.Behaviors;
#endif

namespace Zaliczenie.Mobile.Pages
{
    public partial class ProjectDetailPage : ContentPage
    {
        public ProjectDetailPage(ProjectDetailPageModel model)
        {
            InitializeComponent();

            BindingContext = model;
#if WINDOWS
            ProjectTasksCollectionView.Behaviors.Add(new SingleSelectionKeyboardGuardBehavior());
            IconsCollectionView.Behaviors.Add(new SingleSelectionKeyboardGuardBehavior());
#endif
        }
    }
}
