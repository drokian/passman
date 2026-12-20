using CommunityToolkit.Mvvm.ComponentModel;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// Base class of all view models. <see cref="ObservableObject"/> tells the UI when a property
/// changes; the MVVM Toolkit's source generators write that code at build time.
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
}
