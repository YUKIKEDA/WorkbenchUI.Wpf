using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.Input;

public class FileDropZoneTests
{
    [Fact]
    public void FilterPaths_SingleFile_TakesFirstMatchingFileAndExcludesFolders()
    {
        StaTestRunner.Run(() =>
        {
            var zone = new FileDropZone
            {
                Mode = FileDropMode.SingleFile,
                AcceptExtensions = ".msh; *.inp",
            };

            var filtered = zone.FilterPaths(
                [
                    @"C:\Work\DirA",
                    @"C:\Work\notes.txt",
                    @"C:\Work\model.msh",
                    @"C:\Work\second.inp",
                ],
                isDirectory: path => path.EndsWith("DirA", StringComparison.Ordinal));

            var single = Assert.Single(filtered);
            Assert.Equal(@"C:\Work\model.msh", single);
        });
    }

    [Fact]
    public void FilterPaths_MultipleFiles_RespectsExtensionsDeduplicationAndMaxFiles()
    {
        StaTestRunner.Run(() =>
        {
            var zone = new FileDropZone
            {
                Mode = FileDropMode.MultipleFiles,
                AcceptExtensions = "png, .jpg",
                MaxFiles = 2,
            };

            var filtered = zone.FilterPaths(
                [
                    @"C:\a.PNG",
                    @"C:\a.png",
                    @"C:\b.txt",
                    @"C:\c.jpg",
                    @"C:\d.png",
                ],
                isDirectory: _ => false);

            Assert.Equal([@"C:\a.PNG", @"C:\c.jpg"], filtered);
        });
    }

    [Fact]
    public void FilterPaths_FolderMode_AcceptsOnlyDirectories()
    {
        StaTestRunner.Run(() =>
        {
            var zone = new FileDropZone { Mode = FileDropMode.Folder };
            var filtered = zone.FilterPaths(
                [@"C:\file.txt", @"C:\Run01", @"C:\Run02"],
                isDirectory: p => !p.EndsWith(".txt", StringComparison.Ordinal));

            Assert.Equal([@"C:\Run01", @"C:\Run02"], filtered);
        });
    }

    [Fact]
    public void AddPaths_RemovePath_AndClear_SynchronizeSelectedPathAndHasSelection()
    {
        StaTestRunner.Run(() =>
        {
            var zone = new FileDropZone { Mode = FileDropMode.MultipleFiles };
            IReadOnlyList<string>? eventPaths = null;
            zone.FilesDropped += (_, e) => eventPaths = e.Paths;

            var f1 = Path.GetTempFileName();
            var f2 = Path.GetTempFileName();
            try
            {
                zone.AddPaths([f1, f2]);
                Assert.True(zone.HasSelection);
                Assert.Equal(f1, zone.SelectedPath);
                Assert.Equal(2, zone.SelectedPaths!.Count);
                Assert.Equal([f1, f2], eventPaths);

                Assert.True(zone.RemovePath(f1));
                Assert.Equal(f2, zone.SelectedPath);
                Assert.Single(zone.SelectedPaths);

                zone.Clear();
                Assert.False(zone.HasSelection);
                Assert.Null(zone.SelectedPath);
                Assert.Empty(zone.SelectedPaths);
            }
            finally
            {
                File.Delete(f1);
                File.Delete(f2);
            }
        });
    }

    [Fact]
    public void Browse_WhenBrowseRequestedHandlesEvent_DoesNotOpenOsDialog()
    {
        StaTestRunner.Run(() =>
        {
            var zone = new FileDropZone { Mode = FileDropMode.SingleFile };
            var invoked = false;
            zone.BrowseRequested += (_, e) =>
            {
                invoked = true;
                e.Handled = true;
            };

            zone.Browse();
            Assert.True(invoked);
        });
    }

    [Fact]
    public void Template_ResolvesBrowseAndClearButtons()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var zone = new FileDropZone();
                zone.BeginInit();
                zone.EndInit();
                zone.Measure(new Size(400, 180));
                zone.Arrange(new Rect(0, 0, 400, 180));
                zone.UpdateLayout();

                Assert.NotNull(zone.Template);
                Assert.IsAssignableFrom<ButtonBase>(zone.Template.FindName("PART_BrowseButton", zone));
                Assert.IsAssignableFrom<ButtonBase>(zone.Template.FindName("PART_ClearButton", zone));
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void SelectedPaths_NullFromBindingDoesNotBreakBinding_AndNoDoubleCollectionChangedSync()
    {
        StaTestRunner.Run(() =>
        {
            var host = new CollectionHost();
            var zone = new FileDropZone { DataContext = host };
            zone.SetBinding(FileDropZone.SelectedPathsProperty, new Binding(nameof(CollectionHost.Paths)) { Mode = BindingMode.OneWay });

            Assert.Same(host.Paths, zone.SelectedPaths);
            Assert.Equal(@"C:\first.msh", zone.SelectedPath);

            // Setting bound property to null must NOT overwrite the Binding with a local value.
            host.SetPaths(null);
            Assert.NotNull(BindingOperations.GetBinding(zone, FileDropZone.SelectedPathsProperty));
            Assert.Null(zone.SelectedPaths);
            Assert.Null(zone.SelectedPath);
            Assert.False(zone.HasSelection);

            var next = new ObservableCollection<string> { @"C:\second.msh" };
            host.SetPaths(next);
            Assert.Same(next, zone.SelectedPaths);
            Assert.Equal(@"C:\second.msh", zone.SelectedPath);
        });
    }

    [Fact]
    public void AcceptExtensionsWildcardAndPipe_AndFolderMaxFilesOne_BehaveSafely()
    {
        StaTestRunner.Run(() =>
        {
            var wildcardZone = new FileDropZone
            {
                Mode = FileDropMode.MultipleFiles,
                AcceptExtensions = "*.*",
            };
            var filtered = wildcardZone.FilterPaths([@"C:\a.step", @"C:\b.txt"], isDirectory: _ => false);
            Assert.Equal([@"C:\a.step", @"C:\b.txt"], filtered);

            // Pipe character must not corrupt filter or throw; BrowseRequested verifies cleanly.
            wildcardZone.AcceptExtensions = ".msh|.vtk";
            Assert.Single(wildcardZone.FilterPaths([@"C:\mesh.msh", @"C:\notes.txt"], isDirectory: _ => false));

            // Folder mode with MaxFiles == 1 replaces selection instead of stalling after 1st folder.
            var dir1 = Directory.CreateTempSubdirectory("wb_dz1_");
            var dir2 = Directory.CreateTempSubdirectory("wb_dz2_");
            try
            {
                var folderZone = new FileDropZone { Mode = FileDropMode.Folder, MaxFiles = 1 };
                folderZone.AddPaths([dir1.FullName]);
                Assert.Equal([dir1.FullName], folderZone.SelectedPaths);

                folderZone.AddPaths([dir2.FullName]);
                Assert.Equal([dir2.FullName], folderZone.SelectedPaths);
            }
            finally
            {
                dir1.Delete(true);
                dir2.Delete(true);
            }
        });
    }

    [Fact]
    public void SelectedPath_WhenSelectedPathsIsNull_AssignsDirectlyWithoutNullBounce()
    {
        StaTestRunner.Run(() =>
        {
            var zone = new FileDropZone();
            zone.SetValue(FileDropZone.SelectedPathsProperty, null);

            var observed = new List<string?>();
            var descriptor = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(
                FileDropZone.SelectedPathProperty, typeof(FileDropZone));
            EventHandler handler = (_, _) => observed.Add(zone.SelectedPath);
            descriptor.AddValueChanged(zone, handler);
            try
            {
                zone.SelectedPath = @"C:\a.txt";
            }
            finally
            {
                descriptor.RemoveValueChanged(zone, handler);
            }

            Assert.Equal([@"C:\a.txt"], observed);
            Assert.Equal(@"C:\a.txt", zone.SelectedPath);
            Assert.True(zone.HasSelection);
            Assert.Equal([@"C:\a.txt"], zone.SelectedPaths);
        });
    }

    private sealed class CollectionHost : System.ComponentModel.INotifyPropertyChanged
    {
        private ObservableCollection<string>? _paths = [@"C:\first.msh"];
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<string>? Paths => _paths;

        public void SetPaths(ObservableCollection<string>? next)
        {
            _paths = next;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Paths)));
        }
    }
}
