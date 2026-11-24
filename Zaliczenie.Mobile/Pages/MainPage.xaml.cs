using Zaliczenie.Mobile.Models;
using Zaliczenie.Mobile.PageModels;
#if WINDOWS
using Zaliczenie.Mobile.Behaviors;
#endif

namespace Zaliczenie.Mobile.Pages
{
    public partial class MainPage : ContentPage
    {
        public MainPage(MainPageModel model)
        {
            InitializeComponent();
            BindingContext = model;
#if WINDOWS
            ProjectsCollectionView.Behaviors.Add(new SingleSelectionKeyboardGuardBehavior());
            TasksCollectionView.Behaviors.Add(new SingleSelectionKeyboardGuardBehavior());
#endif
        }
    }
}
