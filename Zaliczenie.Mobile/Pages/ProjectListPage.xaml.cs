#if WINDOWS
using Zaliczenie.Mobile.Behaviors;
#endif
namespace Zaliczenie.Mobile.Pages
{
    public partial class ProjectListPage : ContentPage
    {
        public ProjectListPage(ProjectListPageModel model)
        {
            BindingContext = model;
            InitializeComponent();
#if WINDOWS
            ProjectsCollectionView.Behaviors.Add(new SingleSelectionKeyboardGuardBehavior());
#endif
        }
    }
}
