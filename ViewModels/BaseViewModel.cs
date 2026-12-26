using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Libero.ViewModels;

public abstract class BaseViewModel : ObservableValidator
{
    public virtual bool Busy => false;

}