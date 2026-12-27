using System;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Memo
{
    public class NotePage
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Title { get; set; } = "Untitled page";
        public DateTime LastModified { get; set; } = DateTime.Now;
    }

    public class Section
    {
        public string Name { get; set; } = "New Section";
        public ObservableCollection<NotePage> Pages { get; } = new();
    }

    public class Notebook : INotifyPropertyChanged
    {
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

        public ObservableCollection<Section> Sections { get; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
