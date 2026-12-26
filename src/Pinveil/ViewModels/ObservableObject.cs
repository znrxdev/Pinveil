using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Pinveil.ViewModels;

// INotifyPropertyChanged avisa a los bindings cuando cambia un valor.
// Set protege contra notificaciones redundantes y centraliza el mecanismo.
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Notify(name);
        return true;
    }

    protected void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
