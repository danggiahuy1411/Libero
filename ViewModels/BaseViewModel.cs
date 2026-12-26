using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Libero.ViewModels;

public abstract partial class BaseViewModel : ObservableValidator
{
    [ObservableProperty]
    private BookDetailsViewModel? bookDetails;

    public virtual bool Busy => false;

}