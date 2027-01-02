using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Memo
{
    public abstract class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void Set(ref string field, string value, [CallerMemberName] string? property = null)
        {
            if (field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }

    public class NotePage : Observable
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        private string _title = "Untitled page";
        public string Title { get => _title; set => Set(ref _title, value); }
        public DateTime LastModified { get; set; } = DateTime.Now;
    }

    public class Section : Observable
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        private string _name = "New Section";
        public string Name { get => _name; set => Set(ref _name, value); }
        public ObservableCollection<NotePage> Pages { get; set; } = new();
    }

    public class Notebook : INotifyPropertyChanged
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string? ShelfId { get; set; }

        private string _name = "New Notebook";

        public string Name
        {
            get => _name;
            set
            {
                if (_name == value) return;
                _name = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            }
        }

        private string _color = "#3F6B4F";

        public string Color
        {
            get => _color;
            set
            {
                if (_color == value) return;
                _color = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Color)));
            }
        }

        public ObservableCollection<Section> Sections { get; set;  } = new();

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
