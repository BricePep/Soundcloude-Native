using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Hardcodet.Wpf.TaskbarNotification;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Newtonsoft.Json.Linq;

namespace SoundCloudClient;

public partial class MainWindow : Window
{
	private struct MONITORINFO
	{
		public int Size;

		public RECT Monitor;

		public RECT WorkArea;

		public int Flags;
	}

	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private const uint MONITOR_DEFAULTTONEAREST = 2u;

	public static readonly RoutedCommand TaskbarPrevCommand;

	public static readonly RoutedCommand TaskbarPlayPauseCommand;

	public static readonly RoutedCommand TaskbarNextCommand;

	private readonly SoundCloudService _soundcloud = new SoundCloudService();

	private readonly LocalLibrary _library = new LocalLibrary();

	private readonly GroqService _groqService = new GroqService();

	private readonly RecommendationService _recommendationService;

	private readonly DiscordRpcService _discord = new DiscordRpcService();

	private readonly ObservableCollection<Track> _tracks = new ObservableCollection<Track>();

	private static readonly HttpClient _imageClient;

	private IWavePlayer? _wavePlayer;

	private MediaFoundationReader? _audioReader;

	private EqSampleProvider? _eqProvider;

	private DispatcherTimer _progressTimer;

	private Track? _currentTrack;

	private bool _isPlaying;

	private bool _isDragging;

	private DispatcherTimer? _searchTimer;

	private List<Playlist> _cloudPlaylists = new List<Playlist>();

	private string _currentNavSection = "home";

	private string? _currentPlaylistName;

	private List<Track> _playbackQueue = new List<Track>();

	private int _playbackQueueIndex = -1;

	private bool _isAutoNext;

	private int _playTrackId;

	private bool _menuClickSuppressPlay;

	private bool _suppressSelectionPlay;

	private bool _suppressPlaylistEntryPlay;

	private List<Track> _cachedLikedTracksForHome = new List<Track>();

	private string _settingsPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicBox", "settings.json");

	private bool _sidebarCollapsed;

	private float[] _eqGains = new float[10];

	private bool _discordEnabled = true;

	private string? _settingsBgImagePath;

	private bool _settingsRemoveBg;

	private bool _repeatEnabled;

	private bool _shuffleEnabled;

	private bool _animationsEnabled = true;

	private bool _minimizeToTray;

	private TaskbarIcon TrayIcon;

	private TrackCache _trackCache = new TrackCache(500L);

	private long _cacheLimitMB = 500L;

	private HotkeyService _hotkeys = new HotkeyService();

	private int _navLoadId;

	private Track? _dragTrack;

	private bool _isDraggingTrack;

	private Point _dragStartPoint;

	private ListBoxItem? _dragSourceItem;

	private DragAdorner? _dragAdorner;

	private AdornerLayer? _dragAdornerLayer;

	private int _dragInsertIndex = -1;

	private int _dragSourceIndex = -1;

	private double _dragItemHeight;

	private readonly LyricsService _lyricsService = new LyricsService();

	private readonly LyricsCacheService _lyricsCache = new LyricsCacheService();

	private List<(TimeSpan Time, string Text)> _lyricsLines = new List<(TimeSpan, string)>();

	private List<TextBlock> _lyricsBlocks = new List<TextBlock>();

	private int _lyricsCurrentLine = -1;

	private bool _lyricsSynced;

	private DispatcherTimer? _lyricsSyncTimer;

	private DispatcherTimer? _orbsTimer;
	private readonly List<Ellipse> _orbs = new();
	private readonly Random _orbsRand = new();

	private bool _isMaximized;

	private bool _suppressStateChange;

	private Border? _insertLine;

	private bool _isMuted;

	private double _volumeBeforeMute = 50.0;

	private DispatcherTimer? _toggleDebounceTimer;
	private int _unsavedDialogResult; // 0=none, 1=save, 2=discard, 3=cancel

	private bool _settingsDirty;

	private Dictionary<string, HotkeyBinding> _hotkeyBindings = new Dictionary<string, HotkeyBinding>();

	private string _pendingAccent = "#FFFF7A00";

	private string _pendingAccentLight = "#FFFF9E2E";

	private bool _updatingCustomAccent = true; // block picker events until init completes

	private double _bgBlurRadius;

	private double _bgDarken = 0.5;

	private bool _settingsWasOpenBeforeLyrics;

	private static readonly Color _lyricsActiveClr;

	private static readonly Color _lyricsInactiveClr;

	private static readonly Color _lyricsNearClr;

	private static readonly Duration _lyricsColorDur;

	private static readonly Duration _lyricsSizeDur;













































































































































	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint hwnd, uint dwFlags);

	[DllImport("user32.dll")]
	private static extern bool GetMonitorInfo(nint hMonitor, ref MONITORINFO lpmi);

	private Rect GetCurrentMonitorWorkArea()
	{
		nint hMonitor = MonitorFromWindow(new WindowInteropHelper(this).Handle, 2u);
		MONITORINFO info = new MONITORINFO
		{
			Size = Marshal.SizeOf(typeof(MONITORINFO))
		};
		GetMonitorInfo(hMonitor, ref info);
		return new Rect(info.WorkArea.Left, info.WorkArea.Top, info.WorkArea.Right - info.WorkArea.Left, info.WorkArea.Bottom - info.WorkArea.Top);
	}

	public MainWindow()
	{
		InitializeComponent();
		_recommendationService = new RecommendationService(_soundcloud, _groqService);
		TrayIcon = new TaskbarIcon();
		TrayIcon.IconSource = new BitmapImage(new Uri("pack://application:,,,/Resources/app_icon.png"));
		TrayIcon.ToolTipText = "SC Native";
		TrayIcon.TrayLeftMouseDown += TrayIcon_TrayLeftMouseDown;
		TrayIcon.Visibility = Visibility.Collapsed;
		ContextMenu ctxMenu = new ContextMenu
		{
			Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1A1A1A")),
			BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#20FFFFFF")),
			BorderThickness = new Thickness(1.0),
			Foreground = Brushes.White
		};
		MenuItem showItem = new MenuItem
		{
			Header = "Показать"
		};
		showItem.Click += TrayIcon_ShowWindow;
		MenuItem exitItem = new MenuItem
		{
			Header = "Выйти"
		};
		exitItem.Click += TrayIcon_ExitApp;
		ctxMenu.Items.Add(showItem);
		ctxMenu.Items.Add(new Separator());
		ctxMenu.Items.Add(exitItem);
		TrayIcon.ContextMenu = ctxMenu;
		TracksList.ItemsSource = _tracks;
		_progressTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(500.0)
		};
		_progressTimer.Tick += ProgressTimer_Tick;
		base.CommandBindings.Add(new CommandBinding(TaskbarPrevCommand, delegate(object s, ExecutedRoutedEventArgs e)
		{
			PrevButton_Click(s, null);
		}));
		base.CommandBindings.Add(new CommandBinding(TaskbarPlayPauseCommand, delegate(object s, ExecutedRoutedEventArgs e)
		{
			PlayPauseButton_Click(s, null);
		}));
		base.CommandBindings.Add(new CommandBinding(TaskbarNextCommand, delegate(object s, ExecutedRoutedEventArgs e)
		{
			NextButton_Click(s, null);
		}));
		try
		{
			TaskbarPrev.ImageSource = RenderPackIconToBitmap(new PackIcon
			{
				Kind = PackIconKind.SkipPrevious,
				Width = 18.0,
				Height = 18.0,
				Foreground = Brushes.White
			}, 18, 18);
			TaskbarPlayPause.ImageSource = RenderPackIconToBitmap(new PackIcon
			{
				Kind = PackIconKind.Play,
				Width = 18.0,
				Height = 18.0,
				Foreground = Brushes.White
			}, 18, 18);
			TaskbarNext.ImageSource = RenderPackIconToBitmap(new PackIcon
			{
				Kind = PackIconKind.SkipNext,
				Width = 18.0,
				Height = 18.0,
				Foreground = Brushes.White
			}, 18, 18);
		}
		catch
		{
		}
		UpdateGreeting();
		UpdateNavHighlight();
		LoadSettings();
		LoadBackgroundImage();
		// Sync HSV pickers with loaded accent BEFORE unblocking events
		try
		{
			if (AccentPicker != null) AccentPicker.SelectedColor = ParseColor(_pendingAccent);
			if (AccentLightPicker != null) AccentLightPicker.SelectedColor = ParseColor(_pendingAccentLight);
		}
		catch { }
		_updatingCustomAccent = false; // now allow picker events
		RootBorder.Opacity = 1;
		try
		{
			_discord.Connect();
		}
		catch
		{
			_discordEnabled = false;
		}
		base.Loaded += delegate
		{
			DwmApi.EnableMica(new WindowInteropHelper(this).Handle);
			DwmApi.SetRoundedCorners(new WindowInteropHelper(this).Handle);
			_hotkeys.Initialize(this);
			RegisterDefaultHotkeys();
			AnimateFadeIn(GreetingText, 0, 300);
			AnimateFadeIn(GreetingSub, 100, 300);
		};
	}

	static MainWindow()
	{
		TaskbarPrevCommand = new RoutedCommand();
		TaskbarPlayPauseCommand = new RoutedCommand();
		TaskbarNextCommand = new RoutedCommand();
		_imageClient = new HttpClient();
		_lyricsActiveClr = Color.FromRgb(204, 123, 58);
		_lyricsInactiveClr = Color.FromArgb(85, byte.MaxValue, byte.MaxValue, byte.MaxValue);
		_lyricsNearClr = Color.FromArgb(153, byte.MaxValue, byte.MaxValue, byte.MaxValue);
		_lyricsColorDur = TimeSpan.FromMilliseconds(500.0);
		_lyricsSizeDur = TimeSpan.FromMilliseconds(450.0);
		_imageClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
	}

	private async Task<BitmapImage?> LoadImageAsync(string url)
	{
		try
		{
			byte[] bytes = await _imageClient.GetByteArrayAsync(url);
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.StreamSource = new MemoryStream(bytes);
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			return bitmapImage;
		}
		catch
		{
			return null;
		}
	}

	private void AddTrack(Track track)
	{
		if (!track.IsSectionHeader && !track.IsPlaylist)
		{
			try
			{
				track.IsLiked = _library.IsLiked(track.VideoId);
			}
			catch
			{
			}
			if (_currentTrack != null && track.VideoId == _currentTrack.VideoId)
			{
				track.IsCurrentlyPlaying = true;
			}
		}
		_tracks.Add(track);
		LoadTrackArtwork(track);
	}

	private void AddTracks(IEnumerable<Track> tracks)
	{
		foreach (Track track in tracks)
		{
			AddTrack(track);
		}
	}

	private void LoadTrackArtwork(Track track)
	{
		if (string.IsNullOrEmpty(track.ArtworkUrl))
		{
			return;
		}
		Task.Run(async delegate
		{
			BitmapImage bmp = await LoadImageAsync(track.ArtworkUrl);
			if (bmp != null)
			{
				await base.Dispatcher.InvokeAsync(() => track.Artwork = bmp);
			}
		});
	}

	private void UpdateGreeting()
	{
		string text;
		switch (DateTime.Now.Hour)
		{
		case 5:
		case 6:
		case 7:
		case 8:
		case 9:
		case 10:
		case 11:
			text = "Доброе утро";
			break;
		case 12:
		case 13:
		case 14:
		case 15:
		case 16:
		case 17:
			text = "Добрый день";
			break;
		case 18:
		case 19:
		case 20:
		case 21:
		case 22:
			text = "Добрый вечер";
			break;
		default:
			text = "Доброй ночи";
			break;
		}
		string greeting = text;
		GreetingText.Text = greeting;
		try
		{
			CultureInfo ru = new CultureInfo("ru-RU");
			string dateStr = DateTime.Now.ToString("dddd, d MMMM", ru);
			if (dateStr.Length > 0)
			{
				dateStr = char.ToUpper(dateStr[0], ru) + dateStr.Substring(1);
			}
			GreetingSub.Text = dateStr;
		}
		catch
		{
			GreetingSub.Text = string.Empty;
		}
	}

	private void AnimateFadeIn(FrameworkElement element, int delayMs, int durationMs)
	{
		element.Opacity = 0.0;
		TranslateTransform trans = (TranslateTransform)(element.RenderTransform = new TranslateTransform
		{
			Y = 8.0
		});
		Storyboard storyboard = new Storyboard();
		DoubleAnimation fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(durationMs))
		{
			BeginTime = TimeSpan.FromMilliseconds(delayMs),
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		};
		Storyboard.SetTarget(fade, element);
		Storyboard.SetTargetProperty(fade, new PropertyPath(UIElement.OpacityProperty));
		storyboard.Children.Add(fade);
		DoubleAnimation slide = new DoubleAnimation(8.0, 0.0, TimeSpan.FromMilliseconds(durationMs))
		{
			BeginTime = TimeSpan.FromMilliseconds(delayMs),
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		};
		Storyboard.SetTarget(slide, trans);
		Storyboard.SetTargetProperty(slide, new PropertyPath(TranslateTransform.YProperty));
		storyboard.Children.Add(slide);
		storyboard.Begin();
	}

	private static string FormatPlaylistDuration(int totalSeconds)
	{
		if (totalSeconds <= 0)
		{
			return "";
		}
		TimeSpan ts = TimeSpan.FromSeconds(totalSeconds);
		if (!(ts.TotalHours >= 1.0))
		{
			return ts.ToString("m\\:ss");
		}
		return ts.ToString("h\\:mm\\:ss");
	}

	private void UpdateNavHighlight()
	{
		Button[] obj = new Button[5] { NavHome, NavSearch, NavLikes, NavLibrary, NavSettings };
		string activeSection = _currentNavSection;
		Button[] array = obj;
		foreach (Button btn in array)
		{
			bool isActive = (btn == NavHome && activeSection == "home") || (btn == NavSearch && activeSection == "search") || (btn == NavLikes && activeSection == "likes") || (btn == NavLibrary && activeSection == "library") || (btn == NavSettings && activeSection == "settings");
			btn.Tag = (isActive ? "Active" : null);
		}
		if (CreatePlaylistTopBtn != null)
		{
			CreatePlaylistTopBtn.Visibility = ((!(activeSection == "library")) ? Visibility.Collapsed : Visibility.Visible);
		}
		if (AddLocalMusicBtn != null)
		{
			AddLocalMusicBtn.Visibility = ((!(activeSection == "library")) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private void NavHome_Click(object sender, RoutedEventArgs e)
	{
		HideLyricsPanel();
		if (!HideSettingsPanel()) return;
		_currentNavSection = "home";
		_currentPlaylistName = null;
		UpdateNavHighlight();
		SearchBox.Text = "";
		TracksScroll.ScrollToTop();
		LoadHomeAsync(++_navLoadId);
	}

	private async Task LoadHomeAsync(int loadId)
	{
		_tracks.Clear();
		if (loadId != _navLoadId)
		{
			return;
		}
		List<Track> allTracks = new List<Track>();
		if (_soundcloud.IsLoggedIn)
		{
			GreetingText.Text = "Загружаю рекомендации...";
			if (_cachedLikedTracksForHome.Count == 0)
			{
				List<Track> likes = (await _soundcloud.GetUserLikesAsync()).Item1;
				if (loadId != _navLoadId)
				{
					return;
				}
				if (likes.Count > 0)
				{
					_cachedLikedTracksForHome = likes;
				}
			}
			allTracks.AddRange(_cachedLikedTracksForHome);
			if (_cloudPlaylists.Count == 0)
			{
				List<Playlist> playlists = (await _soundcloud.GetUserPlaylistsAsync()).Item1;
				if (loadId != _navLoadId)
				{
					return;
				}
				if (playlists.Count > 0)
				{
					_cloudPlaylists = playlists;
				}
			}
			foreach (Playlist pl in _cloudPlaylists)
			{
				allTracks.AddRange(pl.Tracks);
			}
		}
		List<Track> localLikes = _library.GetLikes();
		if (localLikes.Count > 0)
		{
			HashSet<string> existingIds = new HashSet<string>(allTracks.Select((Track track3) => track3.VideoId));
			foreach (Track t in localLikes)
			{
				if (!existingIds.Contains(t.VideoId))
				{
					allTracks.Add(t);
				}
			}
		}
		foreach (Playlist playlist in _library.GetPlaylists())
		{
			HashSet<string> existingIds2 = new HashSet<string>(allTracks.Select((Track track3) => track3.VideoId));
			foreach (Track t2 in playlist.Tracks)
			{
				if (!existingIds2.Contains(t2.VideoId))
				{
					allTracks.Add(t2);
				}
			}
		}
		if (allTracks.Count > 0)
		{
			_recommendationService.AnalyzeGenres(allTracks);
			SaveSettings();
			Task.Run(async delegate
			{
				try
				{
					await _recommendationService.AnalyzeLyricsAsync();
					base.Dispatcher.Invoke(delegate
					{
						SaveSettings();
					});
				}
				catch
				{
				}
			});
			List<Track> recommendations = await _recommendationService.GetRecommendationsAsync();
			if (loadId != _navLoadId)
			{
				return;
			}
			UpdateGreeting();
			if (recommendations.Count > 0)
			{
				List<string> genres = _recommendationService.GetTopGenres();
				if (genres.Count > 0)
				{
					AddTrack(new Track
					{
						IsSectionHeader = true,
						Title = "Ваши жанры: " + string.Join(" • ", genres)
					});
				}
				foreach (Track track in recommendations)
				{
					AddTrack(track);
				}
			}
		}
		if (_soundcloud.IsLoggedIn)
		{
			try
			{
				List<Track> scRecs = await _soundcloud.GetRecommendationsAsync();
				if (loadId != _navLoadId)
				{
					return;
				}
				if (scRecs.Count > 0)
				{
					AddTrack(new Track
					{
						IsSectionHeader = true,
						Title = "SoundCloud миксы для вас"
					});
					foreach (Track track2 in scRecs.Take(20))
					{
						AddTrack(track2);
					}
				}
			}
			catch
			{
			}
		}
		if (_tracks.Count == 0)
		{
			UpdateGreeting();
			if (_soundcloud.IsLoggedIn || localLikes.Count > 0)
			{
				AddTrack(new Track
				{
					IsSectionHeader = true,
					Title = "Не удалось подобрать рекомендации. Попробуйте позже."
				});
			}
			else
			{
				AddTrack(new Track
				{
					IsSectionHeader = true,
					Title = "Войдите в аккаунт для персональных рекомендаций"
				});
			}
		}
		else
		{
			UpdateGreeting();
		}
	}

	private void NavSearch_Click(object sender, RoutedEventArgs e)
	{
		HideLyricsPanel();
		if (!HideSettingsPanel()) return;
		_currentNavSection = "search";
		_currentPlaylistName = null;
		UpdateNavHighlight();
		SearchBox.Text = "";
		TracksScroll.ScrollToTop();
		SearchBox.Focus();
	}

	private void NavLikes_Click(object sender, RoutedEventArgs e)
	{
		HideLyricsPanel();
		if (!HideSettingsPanel()) return;
		_currentNavSection = "likes";
		_currentPlaylistName = null;
		UpdateNavHighlight();
		GreetingText.Text = "Лайки";
		SearchBox.Text = "";
		TracksScroll.ScrollToTop();
		if (_soundcloud.IsLoggedIn)
		{
			LoadCloudLikesAsync(++_navLoadId);
		}
		else
		{
			LoadLikes();
		}
	}

	private async Task LoadCloudLikesAsync(int loadId)
	{
		_tracks.Clear();
		var (likes, error) = await _soundcloud.GetUserLikesAsync();
		if (loadId != _navLoadId)
		{
			return;
		}
		if (!string.IsNullOrEmpty(error))
		{
			LoadLikes();
			return;
		}
		foreach (Track track in likes)
		{
			AddTrack(track);
		}
		if (likes.Count > 0)
		{
			_cachedLikedTracksForHome = likes;
			_recommendationService.AnalyzeGenres(likes);
			SaveSettings();
			Task.Run(async delegate
			{
				try
				{
					await _recommendationService.AnalyzeLyricsAsync();
					base.Dispatcher.Invoke(delegate
					{
						SaveSettings();
					});
				}
				catch
				{
				}
			});
		}
		List<Track> localLikes = _library.GetLikes();
		if (localLikes.Count <= 0)
		{
			return;
		}
		HashSet<string> cloudIds = new HashSet<string>(likes.Select((Track t) => t.VideoId));
		List<Track> uniqueLocal = localLikes.Where((Track t) => !cloudIds.Contains(t.VideoId)).ToList();
		if (uniqueLocal.Count <= 0)
		{
			return;
		}
		AddTrack(new Track
		{
			VideoId = "__section_local_likes__",
			Title = "ЛОКАЛЬНЫЕ",
			IsSectionHeader = true
		});
		foreach (Track track2 in uniqueLocal)
		{
			AddTrack(track2);
		}
	}

	private void NavLibrary_Click(object sender, RoutedEventArgs e)
	{
		HideLyricsPanel();
		if (!HideSettingsPanel()) return;
		_currentNavSection = "library";
		_currentPlaylistName = null;
		UpdateNavHighlight();
		GreetingText.Text = "Библиотека";
		SearchBox.Text = "";
		TracksScroll.ScrollToTop();
		if (_soundcloud.IsLoggedIn)
		{
			LoadCloudPlaylistsAsync(++_navLoadId);
		}
		else
		{
			LoadPlaylists();
		}
	}

	private async Task LoadCloudPlaylistsAsync(int loadId)
	{
		_tracks.Clear();
		var (playlists, error) = await _soundcloud.GetUserPlaylistsAsync();
		if (loadId != _navLoadId)
		{
			return;
		}
		if (!string.IsNullOrEmpty(error))
		{
			LoadPlaylists();
			return;
		}
		if (playlists.Count == 0)
		{
			LoadPlaylists();
			return;
		}
		_cloudPlaylists = playlists;
		foreach (Playlist playlist in playlists)
		{
			int totalSec = playlist.Tracks.Sum((Track t) => t.DurationSeconds);
			AddTrack(new Track
			{
				VideoId = playlist.Name,
				Title = playlist.Name,
				ArtistName = $"{playlist.Tracks.Count} треков • {FormatPlaylistDuration(totalSec)}",
				ArtworkUrl = (playlist.Tracks.FirstOrDefault()?.ArtworkUrl ?? ""),
				DurationSeconds = totalSec,
				IsPlaylist = true
			});
		}
		List<Playlist> localPlaylists = _library.GetPlaylists();
		if (localPlaylists.Count <= 0)
		{
			return;
		}
		AddTrack(new Track
		{
			VideoId = "__section_local__",
			Title = "ЛОКАЛЬНЫЕ",
			IsSectionHeader = true
		});
		foreach (Playlist playlist2 in localPlaylists)
		{
			if (!_tracks.Any((Track t) => t.Title == playlist2.Name))
			{
				int totalSec2 = playlist2.Tracks.Sum((Track t) => t.DurationSeconds);
				AddTrack(new Track
				{
					VideoId = playlist2.Name,
					Title = playlist2.Name,
					ArtistName = $"{playlist2.Tracks.Count} треков (локальный) • {FormatPlaylistDuration(totalSec2)}",
					ArtworkUrl = (playlist2.Tracks.FirstOrDefault()?.ArtworkUrl ?? ""),
					DurationSeconds = totalSec2,
					IsPlaylist = true
				});
			}
		}
	}

	private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
	{
		_sidebarCollapsed = !_sidebarCollapsed;
		ToggleSidebarButton.ApplyTemplate();
		PackIcon icon = ToggleSidebarButton.Template.FindName("ToggleIcon", ToggleSidebarButton) as PackIcon;
		double targetWidth;
		if (_sidebarCollapsed)
		{
			targetWidth = 76.0;
			if (icon != null)
			{
				icon.Kind = PackIconKind.ChevronRight;
			}
			UserDisplayName.Visibility = Visibility.Collapsed;
			UserNameText.Visibility = Visibility.Collapsed;
			SetSidebarTextVisibility(Visibility.Collapsed);
		}
		else
		{
			targetWidth = 220.0;
			if (icon != null)
			{
				icon.Kind = PackIconKind.ChevronLeft;
			}
			UserDisplayName.Visibility = Visibility.Visible;
			if (_soundcloud.IsLoggedIn)
			{
				UserNameText.Visibility = Visibility.Visible;
			}
			SetSidebarTextVisibility(Visibility.Visible);
		}
		DoubleAnimation anim = new DoubleAnimation
		{
			From = SidebarBorder.ActualWidth,
			To = targetWidth,
			Duration = TimeSpan.FromMilliseconds(200.0),
			EasingFunction = new QuadraticEase()
		};
		SidebarBorder.BeginAnimation(FrameworkElement.WidthProperty, anim);
	}

	private void SetSidebarTextVisibility(Visibility visibility)
	{
		bool collapsed = visibility == Visibility.Collapsed;
		MenuHeader.Visibility = visibility;

		// Bug report section
		if (BugReportTextWrap != null) BugReportTextWrap.Visibility = visibility;
		if (BugReportButton != null)
		{
			BugReportButton.ApplyTemplate();
			TextBlock lbl = BugReportButton.Template.FindName("BugReportLabel", BugReportButton) as TextBlock;
			PackIcon icn = BugReportButton.Template.FindName("BugReportIcon", BugReportButton) as PackIcon;
			if (lbl != null) lbl.Visibility = (collapsed ? Visibility.Collapsed : Visibility.Visible);
			if (icn != null) icn.Margin = (collapsed ? new Thickness(0.0) : new Thickness(0.0, 0.0, 5.0, 0.0));
		}

		// Suggest section
		if (SuggestTextWrap != null) SuggestTextWrap.Visibility = visibility;
		if (SuggestButton != null)
		{
			SuggestButton.ApplyTemplate();
			TextBlock slbl = SuggestButton.Template.FindName("SuggestLabel", SuggestButton) as TextBlock;
			PackIcon sicn = SuggestButton.Template.FindName("SuggestIcon", SuggestButton) as PackIcon;
			if (slbl != null) slbl.Visibility = (collapsed ? Visibility.Collapsed : Visibility.Visible);
			if (sicn != null) sicn.Margin = (collapsed ? new Thickness(0.0) : new Thickness(0.0, 0.0, 5.0, 0.0));
		}

		UserDisplayName.Visibility = (collapsed ? Visibility.Collapsed : Visibility.Visible);
		if (collapsed)
		{
			AvatarBorder.Visibility = Visibility.Visible;
			AvatarBorder.HorizontalAlignment = HorizontalAlignment.Left;
			ToggleSidebarButton.HorizontalAlignment = HorizontalAlignment.Right;
			ProfileGrid.Margin = new Thickness(6.0, 18.0, 6.0, 12.0);
		}
		else
		{
			AvatarBorder.Visibility = Visibility.Visible;
			AvatarBorder.HorizontalAlignment = HorizontalAlignment.Left;
			ToggleSidebarButton.HorizontalAlignment = HorizontalAlignment.Right;
			ProfileGrid.Margin = new Thickness(14.0, 18.0, 14.0, 12.0);
		}
		(Button, string)[] array = new(Button, string)[5]
		{
			(NavHome, "Главная"),
			(NavSearch, "Поиск"),
			(NavLikes, "Лайки"),
			(NavLibrary, "Библиотека"),
			(NavSettings, "Настройки")
		};
		for (int i = 0; i < array.Length; i++)
		{
			Button btn = array[i].Item1;
			if (!(btn.Content is Grid grid))
			{
				continue;
			}
			if (collapsed)
			{
				grid.Margin = new Thickness(0.0);
				if (grid.ColumnDefinitions.Count >= 2)
				{
					grid.ColumnDefinitions[0].Width = new GridLength(1.0, GridUnitType.Star);
					grid.ColumnDefinitions[1].Width = new GridLength(0.0);
				}
				foreach (object child in grid.Children)
				{
					if (child is TextBlock tb)
					{
						tb.Visibility = Visibility.Collapsed;
					}
					if (child is PackIcon icon)
					{
						icon.HorizontalAlignment = HorizontalAlignment.Center;
					}
				}
				continue;
			}
			grid.Margin = new Thickness(14.0, 0.0, 0.0, 0.0);
			if (grid.ColumnDefinitions.Count >= 2)
			{
				grid.ColumnDefinitions[0].Width = new GridLength(28.0);
				grid.ColumnDefinitions[1].Width = new GridLength(1.0, GridUnitType.Star);
			}
			foreach (object child2 in grid.Children)
			{
				if (child2 is TextBlock tb2)
				{
					tb2.Visibility = Visibility.Visible;
				}
				if (child2 is PackIcon icon2)
				{
					icon2.HorizontalAlignment = HorizontalAlignment.Left;
				}
			}
		}
	}

	private void SaveSettings()
	{
		try
		{
			string dir = System.IO.Path.GetDirectoryName(_settingsPath);
			if (!string.IsNullOrEmpty(dir))
			{
				Directory.CreateDirectory(dir);
			}
			JObject json = new JObject();
			json["oauth_token"] = (_soundcloud.IsLoggedIn ? _soundcloud.GetOAuthToken() : "");
			json["groq_api_key"] = _groqService.GetApiKey() ?? "";
			if (GradientOverlay?.Background is LinearGradientBrush brush)
			{
				json["color1"] = ((brush.GradientStops.Count > 0) ? brush.GradientStops[0].Color.ToString() : "");
				json["color2"] = ((brush.GradientStops.Count > 1) ? brush.GradientStops[1].Color.ToString() : "");
				json["color3"] = ((brush.GradientStops.Count > 2) ? brush.GradientStops[2].Color.ToString() : "");
			}
			json["volume"] = VolumeSlider.Value;
			if (_currentTrack != null)
			{
				JObject trackObj = new JObject();
				trackObj["video_id"] = _currentTrack.VideoId;
				trackObj["title"] = _currentTrack.Title;
				trackObj["artist"] = _currentTrack.ArtistName;
				trackObj["artwork_url"] = _currentTrack.ArtworkUrl;
				trackObj["duration"] = _currentTrack.DurationSeconds;
				json["last_track"] = trackObj;
				json["nav_section"] = _currentNavSection;
				if (!string.IsNullOrEmpty(_currentPlaylistName))
				{
					json["playlist_name"] = _currentPlaylistName;
				}
				int trackIndex = _tracks.IndexOf(_currentTrack);
				if (trackIndex >= 0)
				{
					json["track_index"] = trackIndex;
				}
			}
			JArray eqArr = new JArray();
			float[] eqGains = _eqGains;
			foreach (float g in eqGains)
			{
				eqArr.Add(Math.Round(g, 1));
			}
			json["eq_gains"] = eqArr;
			List<string> topGenres = _recommendationService.GetTopGenres();
			if (topGenres.Count > 0)
			{
				JArray genresArr = new JArray();
				foreach (string g2 in topGenres)
				{
					genresArr.Add(g2);
				}
				json["top_genres"] = genresArr;
			}
			json["discord_enabled"] = _discordEnabled;
			json["accent"] = _pendingAccent;
			json["accent_light"] = _pendingAccentLight;
			json["bg_blur"] = _bgBlurRadius;
			json["bg_darken"] = _bgDarken;
			json["repeat_enabled"] = _repeatEnabled;
			json["shuffle_enabled"] = _shuffleEnabled;
			json["animations_enabled"] = _animationsEnabled;
			json["minimize_to_tray"] = _minimizeToTray;
			json["cache_limit_mb"] = _cacheLimitMB;
			JObject hotkeysObj = new JObject();
			foreach (KeyValuePair<string, HotkeyBinding> kvp in _hotkeyBindings)
			{
				hotkeysObj[kvp.Key] = kvp.Value.ToString();
			}
			json["hotkeys"] = hotkeysObj;
			UserMusicProfile profile = _recommendationService.GetUserProfile();
			if (profile != null && profile.Moods.Count > 0)
			{
				JObject profileObj = new JObject();
				profileObj["moods"] = new JArray(profile.Moods);
				profileObj["languages"] = new JArray(profile.Languages);
				profileObj["energy"] = profile.Energy;
				profileObj["themes"] = new JArray(profile.Themes);
				profileObj["summary"] = profile.Summary;
				json["user_profile"] = profileObj;
			}
			File.WriteAllText(_settingsPath, json.ToString());
		}
		catch
		{
		}
	}

	private void LoadSettings()
	{
		try
		{
			if (!File.Exists(_settingsPath))
			{
				SaveSettings();
				return;
			}
			JObject json = JObject.Parse(File.ReadAllText(_settingsPath));
			string token = json["oauth_token"]?.ToString();
			if (!string.IsNullOrEmpty(token))
			{
				_soundcloud.SetOAuthToken(token);
				UserNameText.Text = "SoundCloud";
				UserNameText.Visibility = Visibility.Visible;
				LoadUserProfileAsync();
			}
			UpdateLoginButtonAppearance();
			string groqKey = json["groq_api_key"]?.ToString();
			if (!string.IsNullOrEmpty(groqKey))
			{
				_groqService.SetApiKey(groqKey);
			}
			string c1 = json["color1"]?.ToString();
			string c2 = json["color2"]?.ToString();
			string c3 = json["color3"]?.ToString();
			if (!string.IsNullOrEmpty(c1) && !string.IsNullOrEmpty(c2) && !string.IsNullOrEmpty(c3))
			{
				LinearGradientBrush brush = new LinearGradientBrush();
				brush.StartPoint = new Point(0.0, 0.0);
				brush.EndPoint = new Point(1.0, 1.0);
				brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c1), 0.0));
				brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c2), 0.5));
				brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c3), 1.0));
				GradientOverlay.Background = brush;
			}
			double? volume = json["volume"]?.Value<double>();
			if (volume.HasValue)
			{
				VolumeSlider.Value = volume.Value;
			}
			string navSection = json["nav_section"]?.ToString();
			string playlistName = json["playlist_name"]?.ToString();
			int savedTrackIndex = json["track_index"]?.Value<int>() ?? (-1);
			if (!string.IsNullOrEmpty(navSection))
			{
				_currentNavSection = navSection;
				_currentPlaylistName = ((!string.IsNullOrEmpty(playlistName)) ? playlistName : null);
				UpdateNavHighlight();
				RestoreNavContextAsync(navSection, playlistName, savedTrackIndex, json);
			}
			else
			{
				RestoreLastTrack(json, -1);
			}
			if (json["eq_gains"] is JArray { Count: 10 } eqArr)
			{
				Slider[] sliders = GetEqSliders();
				for (int i = 0; i < 10; i++)
				{
					_eqGains[i] = (float)eqArr[i].Value<double>();
					sliders[i].Value = _eqGains[i];
				}
			}
			if (json["top_genres"] is JArray { Count: >0 } genresArr)
			{
				_recommendationService.SetTopGenres(genresArr.Select((JToken g) => g.ToString()).ToList());
			}
			string accent = json["accent"]?.ToString();
			string accentLight = json["accent_light"]?.ToString();
			if (!string.IsNullOrEmpty(accent) && !string.IsNullOrEmpty(accentLight))
			{
				_pendingAccent = accent;
				_pendingAccentLight = accentLight;
				ApplyAccentColors(accent, accentLight);
			}
			double? bgBlur = json["bg_blur"]?.Value<double>();
			if (bgBlur.HasValue)
			{
				_bgBlurRadius = bgBlur.Value;
				if (BgBlurSlider != null)
				{
					BgBlurSlider.Value = bgBlur.Value;
				}
			}
			double? bgDarken = json["bg_darken"]?.Value<double>();
			if (bgDarken.HasValue)
			{
				_bgDarken = bgDarken.Value;
				if (BgDarkenSlider != null)
				{
					BgDarkenSlider.Value = bgDarken.Value * 100.0;
				}
			}
			bool? discordEnabled = json["discord_enabled"]?.Value<bool>();
			if (discordEnabled.HasValue)
			{
				_discordEnabled = discordEnabled.Value;
				if (!_discordEnabled)
				{
					_discord.Dispose();
				}
			}
			bool? repeatEnabled = json["repeat_enabled"]?.Value<bool>();
			if (repeatEnabled.HasValue)
			{
				_repeatEnabled = repeatEnabled.Value;
			}
			bool? shuffleEnabled = json["shuffle_enabled"]?.Value<bool>();
			if (shuffleEnabled.HasValue)
			{
				_shuffleEnabled = shuffleEnabled.Value;
				base.Dispatcher.InvokeAsync(delegate
				{
					UpdateShuffleIcon();
				}, DispatcherPriority.Loaded);
			}
			bool? animEnabled = json["animations_enabled"]?.Value<bool>();
			if (animEnabled.HasValue)
			{
				_animationsEnabled = animEnabled.Value;
			}
			bool? minimizeToTray = json["minimize_to_tray"]?.Value<bool>();
			if (minimizeToTray.HasValue)
			{
				_minimizeToTray = minimizeToTray.Value;
				if (_minimizeToTray)
				{
					TrayIcon.Visibility = Visibility.Visible;
				}
			}
			long? cacheLimit = json["cache_limit_mb"]?.Value<long>();
			if (cacheLimit.HasValue && cacheLimit.Value >= 10)
			{
				_cacheLimitMB = cacheLimit.Value;
				_trackCache = new TrackCache(_cacheLimitMB);
			}
			if (json["hotkeys"] is JObject hotkeysObj)
			{
				foreach (JProperty prop in hotkeysObj.Properties())
				{
					HotkeyBinding binding = HotkeyBinding.Parse(prop.Value.ToString());
					if (binding != null)
					{
						_hotkeyBindings[prop.Name] = binding;
					}
				}
			}
			if (json["user_profile"] is JObject profileObj)
			{
				List<string> moods = (from m in profileObj["moods"]?.Values<string>()?.ToList() ?? new List<string>()
					where m != null
					select (m)).ToList();
				List<string> languages = (from l in profileObj["languages"]?.Values<string>()?.ToList() ?? new List<string>()
					where l != null
					select (l)).ToList();
				string energy = profileObj["energy"]?.ToString() ?? "mixed";
				List<string> themes = (from t in profileObj["themes"]?.Values<string>()?.ToList() ?? new List<string>()
					where t != null
					select (t)).ToList();
				string summary = profileObj["summary"]?.ToString() ?? "";
				if (moods.Count > 0)
				{
					_recommendationService.SetUserProfile(new UserMusicProfile
					{
						Moods = moods,
						Languages = languages,
						Energy = energy,
						Themes = themes,
						Summary = summary
					});
				}
			}
		}
		catch
		{
		}
	}

	private async Task RestoreNavContextAsync(string navSection, string? playlistName, int savedTrackIndex, JObject json)
	{
		_ = 2;
		try
		{
			int loadId = ++_navLoadId;
			switch (navSection)
			{
			case "home":
				await LoadHomeAsync(loadId);
				break;
			case "likes":
				GreetingText.Text = "Лайки";
				if (_soundcloud.IsLoggedIn)
				{
					await LoadCloudLikesAsync(loadId);
				}
				else
				{
					LoadLikes();
				}
				break;
			case "library":
				GreetingText.Text = "Библиотека";
				if (_soundcloud.IsLoggedIn)
				{
					await LoadCloudPlaylistsAsync(loadId);
				}
				else
				{
					LoadPlaylists();
				}
				break;
			}
			if (!string.IsNullOrEmpty(playlistName))
			{
				LoadPlaylistTracks(playlistName);
			}
			RestoreLastTrack(json, savedTrackIndex);
		}
		catch
		{
		}
	}

	private void RestoreLastTrack(JObject json, int savedTrackIndex)
	{
		if (!(json["last_track"] is JObject lastTrackObj))
		{
			return;
		}
		Track lastTrack = new Track
		{
			VideoId = (lastTrackObj["video_id"]?.ToString() ?? ""),
			Title = (lastTrackObj["title"]?.ToString() ?? ""),
			ArtistName = (lastTrackObj["artist"]?.ToString() ?? ""),
			ArtworkUrl = (lastTrackObj["artwork_url"]?.ToString() ?? ""),
			DurationSeconds = (lastTrackObj["duration"]?.Value<int>() ?? 0)
		};
		PlayerTitle.Text = lastTrack.Title;
		PlayerArtist.Text = lastTrack.ArtistName;
		_currentTrack = lastTrack;
		LyricsButton.Visibility = Visibility.Visible;
		PlayerLikeButton.Visibility = Visibility.Visible;
		UpdatePlayerLikeButton();
		if (!string.IsNullOrEmpty(lastTrack.ArtworkUrl))
		{
			LoadImageAsync(lastTrack.ArtworkUrl).ContinueWith(delegate(Task<BitmapImage?> t)
			{
				if (t.Result != null)
				{
					base.Dispatcher.InvokeAsync(() => PlayerArtwork.Source = t.Result);
				}
			});
		}
		_suppressSelectionPlay = true;
		if (savedTrackIndex >= 0 && savedTrackIndex < _tracks.Count)
		{
			TracksList.SelectedIndex = savedTrackIndex;
			return;
		}
		bool found = false;
		for (int i = 0; i < _tracks.Count; i++)
		{
			if (_tracks[i].VideoId == lastTrack.VideoId)
			{
				TracksList.SelectedIndex = i;
				found = true;
				break;
			}
		}
		if (!found)
		{
			_suppressSelectionPlay = false;
		}
	}

	private async Task LoadUserProfileAsync()
	{
		_ = 1;
		try
		{
			UserInfo userInfo = await _soundcloud.GetCurrentUserAsync();
			if (userInfo == null)
			{
				return;
			}
			UserDisplayName.Text = userInfo.Username;
			if (!string.IsNullOrEmpty(userInfo.AvatarUrl))
			{
				string avatarUrl = userInfo.AvatarUrl.Replace("-large", "-t200x200");
				BitmapImage bmp = await LoadImageAsync(avatarUrl);
				if (bmp != null)
				{
					UserAvatarImage.Source = bmp;
					UserAvatarImage.Visibility = Visibility.Visible;
					UserAvatarEmoji.Visibility = Visibility.Collapsed;
				}
			}
			UpdateLoginButtonAppearance();
		}
		catch
		{
		}
	}

	private void LoadBackgroundImage()
	{
		string bgPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicBox", "background.jpg");
		if (File.Exists(bgPath))
		{
			try
			{
				byte[] bytes = File.ReadAllBytes(bgPath);
				BitmapImage bmp = new BitmapImage();
				bmp.BeginInit();
				bmp.StreamSource = new MemoryStream(bytes);
				bmp.CacheOption = BitmapCacheOption.OnLoad;
				bmp.EndInit();
				bmp.Freeze();
				BackgroundImage.Source = bmp;
				BackgroundImage.Effect = ((_bgBlurRadius > 0.0) ? new BlurEffect
				{
					Radius = _bgBlurRadius,
					KernelType = KernelType.Gaussian
				} : null);
				GradientOverlay.Opacity = _bgDarken;
				if (BackgroundDarken != null)
				{
					BackgroundDarken.Opacity = _bgDarken;
				}
				return;
			}
			catch
			{
				return;
			}
		}
		BackgroundImage.Source = null;
		BackgroundImage.Effect = null;
		GradientOverlay.Opacity = 1.0;
		if (BackgroundDarken != null)
		{
			BackgroundDarken.Opacity = 0.0;
		}
	}

	private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		DragMove();
	}

	private void CloseButton_Click(object sender, RoutedEventArgs e)
	{
		if (_minimizeToTray)
		{
			Hide();
			return;
		}
		if (_settingsDirty)
		{
			ShowUnsavedDialog();
			if (_unsavedDialogResult == 3) return; // cancel
			if (_unsavedDialogResult == 1) SettingsApply_Click(sender, e);
		}
		SaveSettings();
		_discord.Dispose();
		_hotkeys.Dispose();
		TrayIcon?.Dispose();
		Application.Current.Shutdown();
	}

	private void Window_Closing(object? sender, CancelEventArgs e)
	{
		if (_minimizeToTray)
		{
			e.Cancel = true;
			Hide();
			return;
		}
		if (_settingsDirty)
		{
			ShowUnsavedDialog();
			if (_unsavedDialogResult == 3)
			{
				e.Cancel = true;
				return;
			}
			if (_unsavedDialogResult == 1)
				SettingsApply_Click(sender, null);
		}
		SaveSettings();
		_discord.Dispose();
		_hotkeys.Dispose();
		TrayIcon?.Dispose();
	}

	private async void LoginButton_Click(object sender, RoutedEventArgs e)
	{
		if (_soundcloud.IsLoggedIn)
		{
			if (MessageBox.Show("Выйти из аккаунта?", "Аккаунт", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
			{
				_soundcloud.SetOAuthToken("");
				UserNameText.Text = "";
				UserNameText.Visibility = Visibility.Collapsed;
				UserDisplayName.Text = "SC Native";
				UserAvatarEmoji.Visibility = Visibility.Visible;
				UserAvatarImage.Source = null;
				UserAvatarImage.Visibility = Visibility.Collapsed;
				UpdateLoginButtonAppearance();
				SaveSettings();
			}
			return;
		}
		WebView2LoginWindow loginWindow = new WebView2LoginWindow();
		if (loginWindow.ShowDialog() != true || string.IsNullOrEmpty(loginWindow.OAuthToken))
		{
			return;
		}
		_soundcloud.SetOAuthToken(loginWindow.OAuthToken);
		UserNameText.Text = "Загрузка профиля...";
		UserNameText.Visibility = Visibility.Visible;
		UserInfo userInfo = await _soundcloud.GetCurrentUserAsync();
		if (userInfo != null)
		{
			UserDisplayName.Text = userInfo.Username;
			UserNameText.Text = "SoundCloud";
			if (!string.IsNullOrEmpty(userInfo.AvatarUrl))
			{
				string avatarUrl = userInfo.AvatarUrl.Replace("-large", "-t200x200");
				BitmapImage bmp = await LoadImageAsync(avatarUrl);
				if (bmp != null)
				{
					UserAvatarImage.Source = bmp;
					UserAvatarImage.Visibility = Visibility.Visible;
					UserAvatarEmoji.Visibility = Visibility.Collapsed;
				}
			}
		}
		else
		{
			UserDisplayName.Text = "Аккаунт";
			UserNameText.Text = "Подключён";
		}
		UpdateLoginButtonAppearance();
		SaveSettings();
		MessageBox.Show("Вход выполнен! Теперь можешь загрузить свои плейлисты и лайки.");
	}

	private void UpdateLoginButtonAppearance()
	{
		LoginButton.ApplyTemplate();
		TextBlock loginText = LoginButton.Template.FindName("LoginText", LoginButton) as TextBlock;
		PackIcon loginIcon = LoginButton.Template.FindName("LoginIcon", LoginButton) as PackIcon;
		if (_soundcloud.IsLoggedIn)
		{
			if (loginText != null)
			{
				loginText.Text = "Выйти из аккаунта";
			}
			if (loginIcon != null)
			{
				loginIcon.Kind = PackIconKind.LogoutVariant;
			}
			LoginButton.Background = new SolidColorBrush(Color.FromRgb(232, 17, 35));
			if (SettingsAccountStatus != null)
			{
				SettingsAccountStatus.Text = "Вы вошли как " + UserDisplayName.Text;
			}
		}
		else
		{
			if (loginText != null)
			{
				loginText.Text = "Войти в SoundCloud";
			}
			if (loginIcon != null)
			{
				loginIcon.Kind = PackIconKind.LoginVariant;
			}
			LoginButton.Background = new SolidColorBrush(Color.FromRgb(byte.MaxValue, 122, 0));
			if (SettingsAccountStatus != null)
			{
				SettingsAccountStatus.Text = "Вы не вошли в SoundCloud";
			}
		}
	}

	private async void CloudLikesButton_Click(object sender, RoutedEventArgs e)
	{
		if (!_soundcloud.IsLoggedIn)
		{
			MessageBox.Show("Сначала войди в аккаунт");
			return;
		}
		_tracks.Clear();
		var (likes, error) = await _soundcloud.GetUserLikesAsync();
		if (!string.IsNullOrEmpty(error))
		{
			MessageBox.Show("Ошибка загрузки лайков:\n\n" + error, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Hand);
			return;
		}
		if (likes.Count == 0)
		{
			MessageBox.Show("Лайки не найдены (список пуст)");
			return;
		}
		foreach (Track track in likes)
		{
			AddTrack(track);
		}
	}

	private async void CloudPlaylistsButton_Click(object sender, RoutedEventArgs e)
	{
		if (!_soundcloud.IsLoggedIn)
		{
			MessageBox.Show("Сначала войди в аккаунт");
			return;
		}
		_tracks.Clear();
		var (playlists, error) = await _soundcloud.GetUserPlaylistsAsync();
		if (!string.IsNullOrEmpty(error))
		{
			MessageBox.Show("Ошибка загрузки плейлистов:\n\n" + error, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Hand);
			return;
		}
		if (playlists.Count == 0)
		{
			MessageBox.Show("Плейлисты не найдены (список пуст)");
			return;
		}
		_cloudPlaylists = playlists;
		foreach (Playlist playlist in playlists)
		{
			int totalSec = playlist.Tracks.Sum((Track t) => t.DurationSeconds);
			AddTrack(new Track
			{
				VideoId = playlist.Name,
				Title = playlist.Name,
				ArtistName = $"{playlist.Tracks.Count} треков • {FormatPlaylistDuration(totalSec)}",
				ArtworkUrl = (playlist.Tracks.FirstOrDefault()?.ArtworkUrl ?? ""),
				DurationSeconds = totalSec,
				IsPlaylist = true
			});
		}
	}

	private void MinimizeButton_Click(object sender, RoutedEventArgs e)
	{
		DoubleAnimation anim = new DoubleAnimation
		{
			To = 0.0,
			Duration = TimeSpan.FromMilliseconds(200.0),
			EasingFunction = new QuadraticEase()
		};
		anim.Completed += delegate
		{
			base.WindowState = WindowState.Minimized;
			BeginAnimation(UIElement.OpacityProperty, null);
		};
		BeginAnimation(UIElement.OpacityProperty, anim);
	}

	protected override void OnStateChanged(EventArgs e)
	{
		base.OnStateChanged(e);
		if (!_suppressStateChange)
		{
			if (base.WindowState == WindowState.Maximized)
			{
				_suppressStateChange = true;
				base.WindowState = WindowState.Normal;
				_suppressStateChange = false;
				Rect workArea = GetCurrentMonitorWorkArea();
				base.Left = workArea.Left;
				base.Top = workArea.Top;
				base.Width = workArea.Width;
				base.Height = workArea.Height;
				_isMaximized = true;
				RootBorder.CornerRadius = new CornerRadius(0);
				RootBorder.BorderThickness = new Thickness(0);
				MaximizeIcon.Visibility = Visibility.Collapsed;
				RestoreIcon.Visibility = Visibility.Visible;
				Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0A, 0x0A));
				if (LyricsHeaderScale != null) LyricsHeaderScale.ScaleX = LyricsHeaderScale.ScaleY = 1.25;
			}
			else if (base.WindowState == WindowState.Normal && !_isMaximized)
			{
				RootBorder.CornerRadius = new CornerRadius(10);
				RootBorder.BorderThickness = new Thickness(1);
				Background = Brushes.Transparent;
				if (LyricsHeaderScale != null) LyricsHeaderScale.ScaleX = LyricsHeaderScale.ScaleY = 1.0;
				base.Opacity = 1.0;
				BeginAnimation(UIElement.OpacityProperty, null);
			}
		}
	}

	private void MaximizeButton_Click(object sender, RoutedEventArgs e)
	{
		if (_isMaximized)
		{
			_isMaximized = false;
			RootBorder.CornerRadius = new CornerRadius(10);
			RootBorder.BorderThickness = new Thickness(1);
			Background = Brushes.Transparent;
			if (LyricsHeaderScale != null) LyricsHeaderScale.ScaleX = LyricsHeaderScale.ScaleY = 1.0;
			MaximizeIcon.Visibility = Visibility.Visible;
			RestoreIcon.Visibility = Visibility.Collapsed;
			Rect workArea = GetCurrentMonitorWorkArea();
			base.Width = 1200.0;
			base.Height = 750.0;
			base.Left = workArea.Left + (workArea.Width - base.Width) / 2.0;
			base.Top = workArea.Top + (workArea.Height - base.Height) / 2.0;
		}
		else
		{
			Rect workArea2 = GetCurrentMonitorWorkArea();
			base.Left = workArea2.Left;
			base.Top = workArea2.Top;
			base.Width = workArea2.Width;
			base.Height = workArea2.Height;
			_isMaximized = true;
			RootBorder.CornerRadius = new CornerRadius(0);
			RootBorder.BorderThickness = new Thickness(0);
			Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0A, 0x0A));
			if (LyricsHeaderScale != null) LyricsHeaderScale.ScaleX = LyricsHeaderScale.ScaleY = 1.25;
			MaximizeIcon.Visibility = Visibility.Collapsed;
			RestoreIcon.Visibility = Visibility.Visible;
		}
	}

	private void LikesButton_Click(object sender, RoutedEventArgs e)
	{
		LoadLikes();
	}

	private void LoadLikes()
	{
		_tracks.Clear();
		foreach (Track track in _library.GetLikes())
		{
			AddTrack(track);
		}
	}

	private void PlaylistsButton_Click(object sender, RoutedEventArgs e)
	{
		LoadPlaylists();
	}

	private void LoadPlaylists()
	{
		_tracks.Clear();
		foreach (Playlist playlist in _library.GetPlaylists())
		{
			int totalSec = playlist.Tracks.Sum((Track t) => t.DurationSeconds);
			AddTrack(new Track
			{
				VideoId = playlist.Name,
				Title = playlist.Name,
				ArtistName = $"{playlist.Tracks.Count} треков • {FormatPlaylistDuration(totalSec)}",
				ArtworkUrl = (playlist.Tracks.FirstOrDefault()?.ArtworkUrl ?? ""),
				DurationSeconds = totalSec,
				IsPlaylist = true
			});
		}
	}

	private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
	{
		Storyboard storyboard = new Storyboard();
		DoubleAnimationUsingKeyFrames scale = new DoubleAnimationUsingKeyFrames
		{
			KeyFrames = 
			{
				(DoubleKeyFrame)new EasingDoubleKeyFrame(0.85, TimeSpan.FromMilliseconds(60.0)),
				(DoubleKeyFrame)new EasingDoubleKeyFrame(1.08, TimeSpan.FromMilliseconds(150.0))
				{
					EasingFunction = new BackEase
					{
						Amplitude = 0.4,
						EasingMode = EasingMode.EaseOut
					}
				},
				(DoubleKeyFrame)new EasingDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(250.0))
			}
		};
		Storyboard.SetTarget(scale, PlayPauseButton);
		Storyboard.SetTargetProperty(scale, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
		storyboard.Children.Add(scale);
		DoubleAnimationUsingKeyFrames scaleY = new DoubleAnimationUsingKeyFrames
		{
			KeyFrames = scale.KeyFrames.Clone()
		};
		Storyboard.SetTarget(scaleY, PlayPauseButton);
		Storyboard.SetTargetProperty(scaleY, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
		storyboard.Children.Add(scaleY);
		storyboard.Begin();
		if (_wavePlayer == null && _currentTrack != null)
		{
			PlayTrack(_currentTrack);
		}
		else
		{
			if (_wavePlayer == null)
			{
				return;
			}
			ControlTemplate template = PlayPauseButton.Template;
			System.Windows.Shapes.Path playIcon = (System.Windows.Shapes.Path)template.FindName("PlayIcon", PlayPauseButton);
			StackPanel pauseIcon = (StackPanel)template.FindName("PauseIcon", PlayPauseButton);
			if (_isPlaying)
			{
				_wavePlayer.Pause();
				if (playIcon != null)
				{
					playIcon.Visibility = Visibility.Visible;
				}
				if (pauseIcon != null)
				{
					pauseIcon.Visibility = Visibility.Collapsed;
				}
				if (_discordEnabled)
				{
					_discord.Pause();
				}
				UpdatePauseState(isPaused: true);
			}
			else
			{
				_wavePlayer.Play();
				if (playIcon != null)
				{
					playIcon.Visibility = Visibility.Collapsed;
				}
				if (pauseIcon != null)
				{
					pauseIcon.Visibility = Visibility.Visible;
				}
				if (_discordEnabled && _audioReader != null)
				{
					_discord.Resume((int)_audioReader.CurrentTime.TotalSeconds, (int)_audioReader.TotalTime.TotalSeconds);
				}
				UpdatePauseState(isPaused: false);
			}
			_isPlaying = !_isPlaying;
			UpdateTaskbarPlayPause(_isPlaying);
			UpdateLyricsPlayPause();
		}
	}

	private void UpdatePauseState(bool isPaused)
	{
		if (_currentTrack != null)
		{
			Track displayed = _tracks.FirstOrDefault((Track t) => t.VideoId == _currentTrack.VideoId && !t.IsSectionHeader && !t.IsPlaylist);
			if (displayed != null)
			{
				displayed.IsPaused = isPaused;
			}
			Track queued = _playbackQueue.FirstOrDefault((Track t) => t.VideoId == _currentTrack.VideoId);
			if (queued != null)
			{
				queued.IsPaused = isPaused;
			}
		}
	}

	private void SearchBox_GotFocus(object sender, RoutedEventArgs e)
	{
		if (SearchBorder != null)
			SearchBorder.BorderBrush = (Brush)FindResource("AccentBrush");
	}

	private void SearchBox_LostFocus(object sender, RoutedEventArgs e)
	{
		if (SearchBorder != null)
			SearchBorder.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#15FFFFFF"));
	}

	private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		SearchPlaceholder.Visibility = ((!string.IsNullOrEmpty(SearchBox.Text)) ? Visibility.Collapsed : Visibility.Visible);
		_searchTimer?.Stop();
		_searchTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(500.0)
		};
		_searchTimer.Tick += async delegate
		{
			_searchTimer.Stop();
			await SearchTracks(SearchBox.Text);
		};
		_searchTimer.Start();
	}

	private async Task SearchTracks(string query)
	{
		if (string.IsNullOrWhiteSpace(query))
		{
			return;
		}
		try
		{
			if (!string.IsNullOrEmpty(_currentPlaylistName))
			{
				List<Track> playlistTracks = _tracks.Where(delegate(Track t)
				{
					if (!t.IsSectionHeader && !t.IsPlaylist)
					{
						string title = t.Title;
						if (title == null || !title.Contains(query, StringComparison.OrdinalIgnoreCase))
						{
							return t.ArtistName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false;
						}
						return true;
					}
					return false;
				}).ToList();
				if (playlistTracks.Count > 0)
				{
					_tracks.Clear();
					{
						foreach (Track track in playlistTracks)
						{
							AddTrack(track);
						}
						return;
					}
				}
				_currentPlaylistName = null;
			}
			List<Track> obj = await _soundcloud.SearchAsync(query);
			_tracks.Clear();
			foreach (Track track2 in obj)
			{
				AddTrack(track2);
			}
		}
		catch (Exception ex)
		{
			MessageBox.Show("Ошибка поиска: " + ex.Message);
		}
	}

	private async void TracksList_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_isDraggingTrack)
		{
			TracksList.SelectedItem = null;
		}
		else if (_menuClickSuppressPlay)
		{
			_menuClickSuppressPlay = false;
		}
		else if (_suppressSelectionPlay)
		{
			_suppressSelectionPlay = false;
		}
		else if (_suppressPlaylistEntryPlay)
		{
			_suppressPlaylistEntryPlay = false;
		}
		else if (TracksList.SelectedItem is Track { IsSectionHeader: false } track)
		{
			if (track.IsPlaylist)
			{
				LoadPlaylistTracks(track.VideoId);
			}
			else
			{
				await PlayTrack(track);
			}
		}
	}

	private void LoadPlaylistTracks(string playlistName)
	{
		_currentPlaylistName = playlistName;
		SearchBox.Text = "";
		TracksScroll.ScrollToTop();
		_suppressPlaylistEntryPlay = true;
		Playlist cloudPlaylist = _cloudPlaylists.Find((Playlist p) => p.Name == playlistName);
		if (cloudPlaylist != null)
		{
			_tracks.Clear();
			{
				foreach (Track track in cloudPlaylist.Tracks)
				{
					track.IsInPlaylist = true;
					AddTrack(track);
				}
				return;
			}
		}
		Playlist playlist = _library.GetPlaylists().Find((Playlist p) => p.Name == playlistName);
		if (playlist == null)
		{
			return;
		}
		_tracks.Clear();
		foreach (Track track2 in playlist.Tracks)
		{
			track2.IsInPlaylist = true;
			AddTrack(track2);
		}
	}

	private async Task PlayTrack(Track track)
	{
		int myId = ++_playTrackId;
		try
		{
			_isPlaying = false;
			StopPlayback();
			_currentTrack = track;
			SaveSettings();
			track.IsCurrentlyPlaying = true;
			Track displayedTrack = _tracks.FirstOrDefault((Track t) => t.VideoId == track.VideoId && !t.IsSectionHeader && !t.IsPlaylist);
			if (displayedTrack != null && displayedTrack != track)
			{
				displayedTrack.IsCurrentlyPlaying = true;
			}
			PlayerTitle.Text = track.Title;
			PlayerArtist.Text = track.ArtistName;
			LyricsButton.Visibility = Visibility.Visible;
			PlayerLikeButton.Visibility = Visibility.Visible;
			UpdatePlayerLikeButton();
			UpdateTrayToolTip();
			if (!_isAutoNext)
			{
				_playbackQueue = _tracks.Where((Track t) => !t.IsSectionHeader && !t.IsPlaylist).ToList();
				if (_shuffleEnabled && _playbackQueue.Count > 1)
				{
					Track current = _playbackQueue.FirstOrDefault((Track t) => t.VideoId == track.VideoId);
					_playbackQueue.Remove(current);
					Random rng = new Random();
					for (int i = _playbackQueue.Count - 1; i > 0; i--)
					{
						int j = rng.Next(i + 1);
						List<Track> playbackQueue = _playbackQueue;
						int index = i;
						List<Track> playbackQueue2 = _playbackQueue;
						int index2 = j;
						Track value = _playbackQueue[j];
						Track value2 = _playbackQueue[i];
						playbackQueue[index] = value;
						playbackQueue2[index2] = value2;
					}
					_playbackQueue.Insert(0, current);
					_playbackQueueIndex = 0;
				}
				else
				{
					_playbackQueueIndex = _playbackQueue.FindIndex((Track t) => t.VideoId == track.VideoId);
				}
			}
			_isAutoNext = false;
			if (!string.IsNullOrEmpty(track.ArtworkUrl))
			{
				LoadImageAsync(track.ArtworkUrl).ContinueWith(delegate(Task<BitmapImage?> t)
				{
					if (t.Result != null)
					{
						base.Dispatcher.InvokeAsync(delegate
						{
							PlayerArtwork.Source = t.Result;
							if (LyricsPanel.Visibility == Visibility.Visible)
							{
								LyricsArtwork.Source = t.Result;
							}
						});
					}
				});
			}
			PlayerTitle.Text = track.Title + " (загрузка...)";
			string streamUrl;
			if (!string.IsNullOrEmpty(track.LocalFilePath) && track.VideoId.StartsWith("local_"))
			{
				streamUrl = track.LocalFilePath;
			}
			else
			{
				string cachedPath = _trackCache.GetCachedPath(track.VideoId);
				if (cachedPath != null)
				{
					streamUrl = cachedPath;
				}
				else
				{
					streamUrl = await _soundcloud.GetAudioStreamUrlAsync(track.VideoId);
					if (!string.IsNullOrEmpty(streamUrl))
					{
						_trackCache.CacheInBackground(track.VideoId, streamUrl);
					}
				}
			}
			if (myId != _playTrackId)
			{
				return;
			}
			if (string.IsNullOrEmpty(streamUrl))
			{
				MessageBox.Show("Трек недоступен");
				PlayerTitle.Text = track.Title;
				return;
			}
			await Task.Run(delegate
			{
				_audioReader = new MediaFoundationReader(streamUrl);
			});
			if (myId != _playTrackId)
			{
				return;
			}
			PlayerTitle.Text = track.Title;
			_wavePlayer = new WaveOutEvent();
			Pcm16BitToSampleProvider sampleProvider = new Pcm16BitToSampleProvider(_audioReader);
			_eqProvider = new EqSampleProvider(sampleProvider);
			for (int i2 = 0; i2 < 10; i2++)
			{
				_eqProvider.UpdateBand(i2, _eqGains[i2]);
			}
			SampleToWaveProvider waveProvider = new SampleToWaveProvider(_eqProvider);
			_wavePlayer.Init(waveProvider);
			_wavePlayer.Volume = (float)(VolumeSlider.Value / 100.0);
			double totalSeconds = _audioReader.TotalTime.TotalSeconds;
			if (totalSeconds > 0.0)
			{
				ProgressSlider.Maximum = totalSeconds;
				LyricsProgress.Maximum = totalSeconds;
				TotalTimeText.Text = _audioReader.TotalTime.ToString("m\\:ss");
			}
			else
			{
				ProgressSlider.Maximum = 0.0;
				LyricsProgress.Maximum = 0.0;
				TotalTimeText.Text = "--:--";
			}
			ProgressSlider.Value = 0.0;
			CurrentTimeText.Text = "0:00";
			_wavePlayer.PlaybackStopped += async delegate(object? s, StoppedEventArgs args)
			{
				if (args.Exception == null && _isPlaying)
				{
					await base.Dispatcher.InvokeAsync(delegate
					{
						_isPlaying = false;
						if (_repeatEnabled && _currentTrack != null)
						{
							PlayTrack(_currentTrack);
						}
						else if (_playbackQueueIndex >= 0 && _playbackQueueIndex < _playbackQueue.Count - 1)
						{
							_playbackQueueIndex++;
							_isAutoNext = true;
							Track track2 = _playbackQueue[_playbackQueueIndex];
							PlayTrack(track2);
						}
						else if (_playbackQueue.Count > 0)
						{
							_playbackQueueIndex = 0;
							_isAutoNext = true;
							Track track3 = _playbackQueue[0];
							PlayTrack(track3);
						}
					});
				}
			};
			_wavePlayer.Play();
			_isPlaying = true;
			PlayPauseButton.ApplyTemplate();
			System.Windows.Shapes.Path playIcon = PlayPauseButton.Template.FindName("PlayIcon", PlayPauseButton) as System.Windows.Shapes.Path;
			StackPanel pauseIcon = PlayPauseButton.Template.FindName("PauseIcon", PlayPauseButton) as StackPanel;
			if (playIcon != null)
			{
				playIcon.Visibility = Visibility.Collapsed;
			}
			if (pauseIcon != null)
			{
				pauseIcon.Visibility = Visibility.Visible;
			}
			UpdateTaskbarPlayPause(isPlaying: true);
			_progressTimer.Start();
			if (_discordEnabled)
			{
				_discord.SetListening(track.Title, track.ArtistName, (int)_audioReader.TotalTime.TotalSeconds, 0, track.ArtworkUrl, "https://soundcloud.com/" + track.VideoId);
			}
			if (LyricsPanel.Visibility == Visibility.Visible)
			{
				ShowLyricsPanel();
			}
		}
		catch (Exception ex)
		{
			PlayerTitle.Text = _currentTrack?.Title ?? "Ошибка";
			string msg = ex.Message;
			if (msg.Contains("0x80072EFD") || msg.Contains("0x80072EE2") || msg.Contains("0x80072EE7"))
			{
				MessageBox.Show("Нет подключения к интернету. Проверьте сеть и попробуйте снова.");
			}
			else
			{
				MessageBox.Show("Ошибка воспроизведения: " + msg);
			}
		}
	}

	private void StopPlayback()
	{
		foreach (Track t in _tracks)
		{
			if (t.IsCurrentlyPlaying)
			{
				t.IsCurrentlyPlaying = false;
			}
		}
		foreach (Track t2 in _playbackQueue)
		{
			if (t2.IsCurrentlyPlaying)
			{
				t2.IsCurrentlyPlaying = false;
			}
		}
		if (_currentTrack != null)
		{
			_currentTrack.IsCurrentlyPlaying = false;
		}
		_progressTimer.Stop();
		_wavePlayer?.Stop();
		_wavePlayer?.Dispose();
		_audioReader?.Dispose();
		_wavePlayer = null;
		_audioReader = null;
		_eqProvider = null;
		_isPlaying = false;
		if (_discordEnabled)
		{
			_discord.Clear();
		}
		UpdateTaskbarPlayPause(isPlaying: false);
	}

	private void UpdateTaskbarPlayPause(bool isPlaying)
	{
		if (TaskbarPlayPause == null)
		{
			return;
		}
		try
		{
			if (isPlaying)
			{
				TaskbarPlayPause.ImageSource = RenderPackIconToBitmap(new PackIcon
				{
					Kind = PackIconKind.Pause,
					Width = 18.0,
					Height = 18.0,
					Foreground = Brushes.White
				}, 18, 18);
				TaskbarPlayPause.Description = "Пауза";
			}
			else
			{
				TaskbarPlayPause.ImageSource = RenderPackIconToBitmap(new PackIcon
				{
					Kind = PackIconKind.Play,
					Width = 18.0,
					Height = 18.0,
					Foreground = Brushes.White
				}, 18, 18);
				TaskbarPlayPause.Description = "Воспроизвести";
			}
		}
		catch
		{
		}
	}

	private BitmapSource RenderPackIconToBitmap(PackIcon icon, int width, int height)
	{
		// Use larger render size for sharper icons, then scale down
		int renderSize = width * 2;
		icon.Width = renderSize;
		icon.Height = renderSize;
		icon.Measure(new Size(renderSize, renderSize));
		icon.Arrange(new Rect(0.0, 0.0, renderSize, renderSize));
		icon.UpdateLayout();
		RenderTargetBitmap rtb = new RenderTargetBitmap(renderSize, renderSize, 96.0, 96.0, PixelFormats.Pbgra32);
		rtb.Render(icon);
		rtb.Freeze();
		// Scale down to target size for crisp result
		RenderTargetBitmap final = new RenderTargetBitmap(width, height, 96.0, 96.0, PixelFormats.Pbgra32);
		Image img = new Image { Source = rtb, Width = width, Height = height };
		img.Measure(new Size(width, height));
		img.Arrange(new Rect(0, 0, width, height));
		final.Render(img);
		final.Freeze();
		return final;
	}

	private BitmapSource RenderDrawingToBitmap(DrawingImage drawingImage, int width, int height)
	{
		drawingImage.Drawing.Freeze();
		Image img = new Image
		{
			Source = drawingImage,
			Width = width,
			Height = height
		};
		img.Measure(new Size(width, height));
		img.Arrange(new Rect(0.0, 0.0, width, height));
		RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap(width, height, 96.0, 96.0, PixelFormats.Pbgra32);
		renderTargetBitmap.Render(img);
		renderTargetBitmap.Freeze();
		return renderTargetBitmap;
	}

	private void PrevButton_Click(object sender, RoutedEventArgs e)
	{
		if (_playbackQueueIndex > 0)
		{
			_playbackQueueIndex--;
			_isAutoNext = true;
			Track prevTrack = _playbackQueue[_playbackQueueIndex];
			int idx = _tracks.IndexOf(_tracks.FirstOrDefault((Track t) => t.VideoId == prevTrack.VideoId));
			if (idx >= 0)
			{
				TracksList.SelectedIndex = idx;
			}
			else
			{
				PlayTrack(prevTrack);
			}
		}
	}

	private void NextButton_Click(object sender, RoutedEventArgs e)
	{
		if (_playbackQueueIndex >= 0 && _playbackQueueIndex < _playbackQueue.Count - 1)
		{
			_playbackQueueIndex++;
			_isAutoNext = true;
			Track nextTrack = _playbackQueue[_playbackQueueIndex];
			int idx = _tracks.IndexOf(_tracks.FirstOrDefault((Track t) => t.VideoId == nextTrack.VideoId));
			if (idx >= 0)
			{
				TracksList.SelectedIndex = idx;
			}
			else
			{
				PlayTrack(nextTrack);
			}
		}
	}

	private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (_wavePlayer != null)
		{
			_wavePlayer.Volume = (float)(e.NewValue / 100.0);
		}
		double vol = e.NewValue;
		PackIconKind newKind = ((vol == 0.0) ? PackIconKind.VolumeOff : ((vol < 33.0) ? PackIconKind.VolumeLow : ((vol < 66.0) ? PackIconKind.VolumeMedium : PackIconKind.VolumeHigh)));
		if (VolumeIcon.Kind != newKind)
		{
			VolumeIcon.Kind = newKind;
			AnimateVolumeIcon();
		}
	}

	private void VolumeIconButton_Click(object sender, RoutedEventArgs e)
	{
		ToggleMute();
	}

	private void AnimateVolumeIcon()
	{
		Storyboard storyboard = new Storyboard();
		DoubleAnimation scaleUp = new DoubleAnimation(1.0, 1.25, TimeSpan.FromMilliseconds(80.0));
		DoubleAnimation scaleDown = new DoubleAnimation(1.25, 1.0, TimeSpan.FromMilliseconds(100.0))
		{
			BeginTime = TimeSpan.FromMilliseconds(80.0)
		};
		Storyboard.SetTarget(scaleUp, VolumeIcon);
		Storyboard.SetTargetProperty(scaleUp, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
		Storyboard.SetTarget(scaleDown, VolumeIcon);
		Storyboard.SetTargetProperty(scaleDown, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
		storyboard.Children.Add(scaleUp);
		storyboard.Children.Add(scaleDown);
		DoubleAnimation scaleUpY = new DoubleAnimation(1.0, 1.25, TimeSpan.FromMilliseconds(80.0));
		DoubleAnimation scaleDownY = new DoubleAnimation(1.25, 1.0, TimeSpan.FromMilliseconds(100.0))
		{
			BeginTime = TimeSpan.FromMilliseconds(80.0)
		};
		Storyboard.SetTarget(scaleUpY, VolumeIcon);
		Storyboard.SetTargetProperty(scaleUpY, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
		Storyboard.SetTarget(scaleDownY, VolumeIcon);
		Storyboard.SetTargetProperty(scaleDownY, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
		storyboard.Children.Add(scaleUpY);
		storyboard.Children.Add(scaleDownY);
		storyboard.Begin();
	}

	private void ProgressSlider_PreviewMouseDown(object sender, MouseButtonEventArgs e)
	{
		_isDragging = true;
	}

	private void ProgressSlider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
	{
		if (_audioReader != null)
		{
			_audioReader.CurrentTime = TimeSpan.FromSeconds(ProgressSlider.Value);
			if (_discordEnabled)
			{
				_discord.SeekTo((int)_audioReader.CurrentTime.TotalSeconds, (int)_audioReader.TotalTime.TotalSeconds);
			}
		}
		// Delay re-enabling the timer update so the seek has time to take effect
		// Without this, the progress timer overwrites the slider value with the old position
		DispatcherTimer delayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
		delayTimer.Tick += (s, args) =>
		{
			_isDragging = false;
			delayTimer.Stop();
		};
		delayTimer.Start();
	}

	private void ProgressTimer_Tick(object sender, EventArgs e)
	{
		try
		{
			if (_audioReader == null || _wavePlayer == null || !_isPlaying || _isDragging)
			{
				return;
			}
			TimeSpan current = _audioReader.CurrentTime;
			TimeSpan total = _audioReader.TotalTime;
			if (total.TotalSeconds > 0.0 && ProgressSlider.Maximum != total.TotalSeconds)
			{
				ProgressSlider.Maximum = total.TotalSeconds;
				LyricsProgress.Maximum = total.TotalSeconds;
			}
			if (total.TotalSeconds > 0.0)
			{
				ProgressSlider.Value = current.TotalSeconds;
				CurrentTimeText.Text = current.ToString("m\\:ss");
				TotalTimeText.Text = total.ToString("m\\:ss");
				if (LyricsPanel.Visibility == Visibility.Visible)
				{
					LyricsProgress.Value = current.TotalSeconds;
					LyricsCurrentTime.Text = current.ToString("m\\:ss");
					LyricsTotalTime.Text = total.ToString("m\\:ss");
				}
			}
			else
			{
				CurrentTimeText.Text = current.ToString("m\\:ss");
			}
		}
		catch
		{
		}
	}

	private void TrackMenuButton_Click(object sender, RoutedEventArgs e)
	{
		e.Handled = true;
		if (!(sender is Button { DataContext: Track { IsSectionHeader: false } track }))
		{
			return;
		}
		_menuClickSuppressPlay = true;
		TracksList.SelectedItem = track;
		try
		{
			ContextMenu menu = new ContextMenu();
			menu.Style = FindResource("MaterialDesignContextMenu") as Style;
			if (track.IsPlaylist)
			{
				MenuItem deleteItem = new MenuItem
				{
					Header = "Удалить плейлист"
				};
				deleteItem.Click += DeletePlaylist_Click;
				menu.Items.Add(deleteItem);
			}
			else
			{
				MenuItem downloadItem = new MenuItem
				{
					Header = "Скачать трек"
				};
				downloadItem.Click += DownloadTrack_Click;
				menu.Items.Add(downloadItem);
				if (!string.IsNullOrEmpty(_currentPlaylistName))
				{
					MenuItem removePlItem = new MenuItem
					{
						Header = "Убрать из плейлиста"
					};
					removePlItem.Click += RemoveFromPlaylist_Click;
					menu.Items.Add(removePlItem);
				}
			}
			menu.PlacementTarget = this;
			menu.Placement = PlacementMode.MousePoint;
			menu.IsOpen = true;
		}
		catch (Exception ex)
		{
			MessageBox.Show("Ошибка меню: " + ex.Message);
		}
	}

	private async void DownloadTrack_Click(object? sender, RoutedEventArgs e)
	{
		if (!(TracksList.SelectedItem is Track { IsSectionHeader: false, IsPlaylist: false } track))
		{
			return;
		}
		try
		{
			string streamUrl = await _soundcloud.GetAudioStreamUrlAsync(track.VideoId);
			if (string.IsNullOrEmpty(streamUrl))
			{
				MessageBox.Show("Не удалось получить ссылку для скачивания", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Exclamation);
				return;
			}
			SaveFileDialog dialog = new SaveFileDialog
			{
				FileName = (track.ArtistName + " - " + track.Title).ReplaceInvalidFileNameChars(),
				Filter = "MP3 файлы|*.mp3|Все файлы|*.*",
				DefaultExt = ".mp3"
			};
			if (dialog.ShowDialog() == true)
			{
				using HttpClient client = new HttpClient();
				byte[] bytes = await client.GetByteArrayAsync(streamUrl);
				await File.WriteAllBytesAsync(dialog.FileName, bytes);
				MessageBox.Show("Трек скачан!", "Готово", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			}
		}
		catch (Exception ex)
		{
			MessageBox.Show("Ошибка скачивания: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	private void Heart_Click(object sender, RoutedEventArgs e)
	{
		e.Handled = true;
		if (sender is Button { DataContext: Track { IsSectionHeader: false, IsPlaylist: false } track } btn)
		{
			if (track.IsLiked)
			{
				_library.RemoveLike(track.VideoId);
				track.IsLiked = false;
			}
			else
			{
				_library.AddLike(track);
				track.IsLiked = true;
				AnimateHeartPulse(btn);
			}
			UpdatePlayerLikeButton();
		}
	}

	private void PlayerLikeButton_Click(object sender, RoutedEventArgs e)
	{
		if (_currentTrack != null)
		{
			if (_currentTrack.IsLiked)
			{
				_library.RemoveLike(_currentTrack.VideoId);
				_currentTrack.IsLiked = false;
			}
			else
			{
				_library.AddLike(_currentTrack);
				_currentTrack.IsLiked = true;
				AnimateHeartPulse(PlayerLikeButton);
			}
			UpdatePlayerLikeButton();
			Track displayed = _tracks.FirstOrDefault((Track t) => t.VideoId == _currentTrack.VideoId && !t.IsSectionHeader && !t.IsPlaylist);
			if (displayed != null)
			{
				displayed.IsLiked = _currentTrack.IsLiked;
			}
		}
	}

	private void UpdatePlayerLikeButton()
	{
		if (_currentTrack != null)
		{
			PlayerLikeButton.ApplyTemplate();
			if (PlayerLikeButton.Template.FindName("PlayerLikeIcon", PlayerLikeButton) is PackIcon icon)
			{
				icon.Kind = (_currentTrack.IsLiked ? PackIconKind.Heart : PackIconKind.HeartOutline);
				icon.Foreground = (_currentTrack.IsLiked ? ((Brush)FindResource("AccentBrush")) : new SolidColorBrush(Color.FromArgb(byte.MaxValue, 85, 85, 85)));
			}
		}
	}

	private void AnimateHeartPulse(Button btn)
	{
		try
		{
			Transform transform = (btn.Template?.FindName("Bd", btn) as Border)?.RenderTransform;
			ScaleTransform scale = transform as ScaleTransform;
			if (scale != null)
			{
				DoubleAnimation grow = new DoubleAnimation(1.0, 1.35, TimeSpan.FromMilliseconds(120.0))
				{
					EasingFunction = new QuadraticEase
					{
						EasingMode = EasingMode.EaseOut
					}
				};
				DoubleAnimation shrink = new DoubleAnimation(1.35, 1.0, TimeSpan.FromMilliseconds(180.0))
				{
					EasingFunction = new QuadraticEase
					{
						EasingMode = EasingMode.EaseIn
					}
				};
				grow.Completed += delegate
				{
					scale.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
				};
				scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
				DoubleAnimation growY = new DoubleAnimation(1.0, 1.35, TimeSpan.FromMilliseconds(120.0))
				{
					EasingFunction = new QuadraticEase
					{
						EasingMode = EasingMode.EaseOut
					}
				};
				DoubleAnimation shrinkY = new DoubleAnimation(1.35, 1.0, TimeSpan.FromMilliseconds(180.0))
				{
					EasingFunction = new QuadraticEase
					{
						EasingMode = EasingMode.EaseIn
					}
				};
				growY.Completed += delegate
				{
					scale.BeginAnimation(ScaleTransform.ScaleYProperty, shrinkY);
				};
				scale.BeginAnimation(ScaleTransform.ScaleYProperty, growY);
			}
		}
		catch
		{
		}
	}

	private void AddToPlaylistButton_Click(object sender, RoutedEventArgs e)
	{
		e.Handled = true;
		if (!(sender is Button { DataContext: Track { IsSectionHeader: false, IsPlaylist: false } track }))
		{
			return;
		}
		List<Playlist> playlists = _library.GetPlaylists();
		if (playlists.Count == 0)
		{
			MessageBox.Show("Сначала создайте плейлист");
			return;
		}
		PlaylistPickerDialog dialog = new PlaylistPickerDialog(playlists, (Color)base.Resources["AccentColor"], (Color)base.Resources["AccentLightColor"]);
		if (dialog.ShowDialog() == true)
		{
			string selectedPlaylist = dialog.SelectedPlaylistName;
			_library.AddToPlaylist(selectedPlaylist, track);
		}
	}

	private async void LikeTrack_Click(object sender, RoutedEventArgs e)
	{
		if (TracksList.SelectedItem is Track { IsPlaylist: false } track)
		{
			if (track.IsLiked)
			{
				_library.RemoveLike(track.VideoId);
				track.IsLiked = false;
			}
			else
			{
				_library.AddLike(track);
				track.IsLiked = true;
			}
		}
	}

	private void AddToPlaylist_Click(object sender, RoutedEventArgs e)
	{
		if (!(TracksList.SelectedItem is Track { IsPlaylist: false } track))
		{
			return;
		}
		List<Playlist> playlists = _library.GetPlaylists();
		if (playlists.Count == 0)
		{
			MessageBox.Show("Сначала создайте плейлист");
			return;
		}
		PlaylistPickerDialog dialog = new PlaylistPickerDialog(playlists, (Color)base.Resources["AccentColor"], (Color)base.Resources["AccentLightColor"]);
		if (dialog.ShowDialog() == true)
		{
			string selectedPlaylist = dialog.SelectedPlaylistName;
			_library.AddToPlaylist(selectedPlaylist, track);
			MessageBox.Show("✅ Трек добавлен в \"" + selectedPlaylist + "\"!");
		}
	}

	private void RemoveLike_Click(object sender, RoutedEventArgs e)
	{
		if (TracksList.SelectedItem is Track { IsPlaylist: false, IsLiked: not false } track)
		{
			_library.RemoveLike(track.VideoId);
			track.IsLiked = false;
			if (_currentNavSection == "likes")
			{
				_tracks.Remove(track);
			}
		}
	}

	private void RemoveFromPlaylist_Click(object sender, RoutedEventArgs e)
	{
		if (!(TracksList.SelectedItem is Track { IsPlaylist: false } track))
		{
			return;
		}
		if (string.IsNullOrEmpty(_currentPlaylistName))
		{
			List<Playlist> playlists = _library.GetPlaylists();
			if (playlists.Count == 0)
			{
				MessageBox.Show("Нет плейлистов");
				return;
			}
			PlaylistPickerDialog dialog = new PlaylistPickerDialog(playlists, (Color)base.Resources["AccentColor"], (Color)base.Resources["AccentLightColor"]);
			if (dialog.ShowDialog() == true)
			{
				string selectedPlaylist = dialog.SelectedPlaylistName;
				_library.RemoveFromPlaylist(selectedPlaylist, track.VideoId);
				MessageBox.Show("Трек удалён из \"" + selectedPlaylist + "\"");
			}
		}
		else
		{
			_library.RemoveFromPlaylist(_currentPlaylistName, track.VideoId);
			_tracks.Remove(track);
			MessageBox.Show("Трек удалён из \"" + _currentPlaylistName + "\"");
		}
	}

	private void DeletePlaylist_Click(object sender, RoutedEventArgs e)
	{
		if (TracksList.SelectedItem is Track { IsPlaylist: not false } track && MessageBox.Show("Удалить плейлист \"" + track.Title + "\"?", "Удаление плейлиста", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) == MessageBoxResult.Yes)
		{
			_library.DeletePlaylist(track.Title);
			_tracks.Remove(track);
			MessageBox.Show("Плейлист \"" + track.Title + "\" удалён");
		}
	}

	private void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
	{
		ScrollViewer obj = sender as ScrollViewer;
		obj.ScrollToVerticalOffset(obj.VerticalOffset - (double)e.Delta / 3.0);
		e.Handled = true;
	}

	private void TrackItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (!string.IsNullOrEmpty(_currentPlaylistName) && sender is ListBoxItem { DataContext: Track { IsSectionHeader: false, IsPlaylist: false } track } item)
		{
			_dragTrack = track;
			_dragSourceItem = item;
			_dragSourceIndex = _tracks.IndexOf(track);
			_dragStartPoint = e.GetPosition(null);
			_isDraggingTrack = false;
		}
	}

	private void TrackItem_PreviewMouseMove(object sender, MouseEventArgs e)
	{
		if (string.IsNullOrEmpty(_currentPlaylistName) || _dragTrack == null)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			CancelDrag();
			return;
		}
		if (!_isDraggingTrack)
		{
			Point pos = e.GetPosition(null);
			Vector diff = _dragStartPoint - pos;
			if (Math.Abs(diff.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(diff.Y) < SystemParameters.MinimumVerticalDragDistance)
			{
				return;
			}
			StartDrag(sender);
		}
		if (_isDraggingTrack)
		{
			UpdateDrag(e.GetPosition(TracksList));
		}
	}

	private void StartDrag(object sender)
	{
		_isDraggingTrack = true;
		_dragItemHeight = _dragSourceItem?.ActualHeight ?? 56.0;
		try
		{
			AdornerLayer adornerLayer = AdornerLayer.GetAdornerLayer(TracksList);
			if (adornerLayer != null && _dragSourceItem != null)
			{
				Size size = _dragSourceItem.RenderSize;
				RenderTargetBitmap bmp = new RenderTargetBitmap(Math.Max(1, (int)size.Width), Math.Max(1, (int)size.Height), 96.0, 96.0, PixelFormats.Pbgra32);
				bmp.Render(_dragSourceItem);
				bmp.Freeze();
				Image image = new Image
				{
					Source = bmp,
					Width = size.Width,
					Height = size.Height
				};
				image.Measure(size);
				image.Arrange(new Rect(size));
				_dragAdorner = new DragAdorner(TracksList, image);
				_dragAdornerLayer = adornerLayer;
				adornerLayer.Add(_dragAdorner);
			}
		}
		catch
		{
		}
		if (_dragSourceItem != null)
		{
			_dragSourceItem.Visibility = Visibility.Hidden;
		}
		Mouse.Capture(TracksList, CaptureMode.SubTree);
		TracksList.MouseMove += DragMouseMove;
		TracksList.MouseLeftButtonUp += DragMouseUp;
		TracksList.LostMouseCapture += DragLostCapture;
	}

	private void DragMouseMove(object sender, MouseEventArgs e)
	{
		if (_isDraggingTrack)
		{
			Point pos = e.GetPosition(TracksList);
			UpdateDrag(pos);
		}
	}

	private void UpdateDrag(Point posInList)
	{
		if (_dragAdorner != null)
		{
			_dragAdorner.SetPosition(posInList.X - 30.0, posInList.Y - _dragItemHeight / 2.0);
		}
		int insertIdx = GetDropInsertIndex(posInList);
		if (insertIdx == _dragSourceIndex || insertIdx == _dragSourceIndex + 1)
		{
			if (_dragInsertIndex != insertIdx)
			{
				_dragInsertIndex = insertIdx;
				ClearAllShifts();
				RemoveInsertLine();
			}
		}
		else if (insertIdx != _dragInsertIndex)
		{
			_dragInsertIndex = insertIdx;
			ApplyShiftAnimation(insertIdx);
		}
	}

	private void DragMouseUp(object sender, MouseButtonEventArgs e)
	{
		if (_isDraggingTrack)
		{
			CompleteDrop();
		}
	}

	private void DragLostCapture(object sender, MouseEventArgs e)
	{
		if (_isDraggingTrack)
		{
			CompleteDrop();
		}
	}

	private void CompleteDrop()
	{
		TracksList.MouseMove -= DragMouseMove;
		TracksList.MouseLeftButtonUp -= DragMouseUp;
		TracksList.LostMouseCapture -= DragLostCapture;
		Mouse.Capture(null);
		if (_dragAdorner != null && _dragAdornerLayer != null)
		{
			_dragAdornerLayer.Remove(_dragAdorner);
			_dragAdorner = null;
			_dragAdornerLayer = null;
		}
		ClearAllShifts();
		RemoveInsertLine();
		if (_dragSourceItem != null)
		{
			_dragSourceItem.Visibility = Visibility.Visible;
			_dragSourceItem.Opacity = 1.0;
		}
		if (_dragTrack != null && _dragInsertIndex >= 0 && _dragSourceIndex >= 0 && _dragInsertIndex != _dragSourceIndex && _dragInsertIndex != _dragSourceIndex + 1)
		{
			int targetIdx = _dragInsertIndex;
			if (targetIdx > _dragSourceIndex)
			{
				targetIdx--;
			}
			if (targetIdx != _dragSourceIndex && targetIdx >= 0 && targetIdx < _tracks.Count)
			{
				_tracks.Move(_dragSourceIndex, targetIdx);
				List<Track> playlistTracks = _tracks.Where((Track t) => !t.IsSectionHeader && !t.IsPlaylist).ToList();
				_library.ReorderPlaylist(_currentPlaylistName, playlistTracks);
				RebuildPlaybackQueue();
			}
		}
		_isDraggingTrack = false;
		_dragTrack = null;
		_dragSourceItem = null;
		_dragInsertIndex = -1;
		_dragSourceIndex = -1;
	}

	private void CancelDrag()
	{
		if (!_isDraggingTrack)
		{
			_dragTrack = null;
			_dragSourceItem = null;
			return;
		}
		TracksList.MouseMove -= DragMouseMove;
		TracksList.MouseLeftButtonUp -= DragMouseUp;
		TracksList.LostMouseCapture -= DragLostCapture;
		Mouse.Capture(null);
		if (_dragAdorner != null && _dragAdornerLayer != null)
		{
			_dragAdornerLayer.Remove(_dragAdorner);
			_dragAdorner = null;
			_dragAdornerLayer = null;
		}
		ClearAllShifts();
		RemoveInsertLine();
		if (_dragSourceItem != null)
		{
			_dragSourceItem.Visibility = Visibility.Visible;
			_dragSourceItem.Opacity = 1.0;
		}
		_isDraggingTrack = false;
		_dragTrack = null;
		_dragSourceItem = null;
		_dragInsertIndex = -1;
		_dragSourceIndex = -1;
	}

	private int GetDropInsertIndex(Point pos)
	{
		for (int i = 0; i < _tracks.Count; i++)
		{
			if (_tracks[i].IsSectionHeader)
			{
				continue;
			}
			ListBoxItem container = (ListBoxItem)TracksList.ItemContainerGenerator.ContainerFromIndex(i);
			if (container != null && container.Visibility == Visibility.Visible)
			{
				double itemCenter = container.TransformToAncestor(TracksList).Transform(new Point(0.0, 0.0)).Y + container.ActualHeight / 2.0;
				if (pos.Y < itemCenter)
				{
					return i;
				}
			}
		}
		return _tracks.Count;
	}

	private void ApplyShiftAnimation(int insertIndex)
	{
		ClearAllShifts();
		RemoveInsertLine();
		bool insertBelow = insertIndex > _dragSourceIndex;
		for (int i = 0; i < _tracks.Count; i++)
		{
			if (_tracks[i].IsSectionHeader)
			{
				continue;
			}
			ListBoxItem container = (ListBoxItem)TracksList.ItemContainerGenerator.ContainerFromIndex(i);
			if (container == null || i == _dragSourceIndex)
			{
				continue;
			}
			bool num;
			if (!insertBelow)
			{
				if (i < insertIndex)
				{
					continue;
				}
				num = i < _dragSourceIndex;
			}
			else
			{
				if (i <= _dragSourceIndex)
				{
					continue;
				}
				num = i < insertIndex;
			}
			if (num)
			{
				double offset = (insertBelow ? (0.0 - (_dragItemHeight + 4.0)) : (_dragItemHeight + 4.0));
				TranslateTransform trans = new TranslateTransform
				{
					Y = offset
				};
				container.RenderTransform = trans;
				container.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, offset, TimeSpan.FromMilliseconds(120.0)));
			}
		}
		ShowInsertLine(insertIndex);
	}

	private void ClearAllShifts()
	{
		for (int i = 0; i < _tracks.Count; i++)
		{
			ListBoxItem container = (ListBoxItem)TracksList.ItemContainerGenerator.ContainerFromIndex(i);
			if (container != null)
			{
				container.RenderTransform = null;
			}
		}
	}

	private void ShowInsertLine(int insertIndex)
	{
		RemoveInsertLine();
		if (insertIndex <= 0 || insertIndex > _tracks.Count)
		{
			return;
		}
		int targetIdx = ((insertIndex < _tracks.Count) ? insertIndex : (_tracks.Count - 1));
		ListBoxItem container = (ListBoxItem)TracksList.ItemContainerGenerator.ContainerFromIndex(targetIdx);
		if (container == null)
		{
			return;
		}
		Border bdBorder = FindVisualChild<Border>(container, "Bd");
		if (bdBorder != null)
		{
			_insertLine = new Border
			{
				Height = 3.0,
				Background = (Brush)FindResource("AccentBrush"),
				CornerRadius = new CornerRadius(1.5),
				Margin = new Thickness(4.0, 0.0, 4.0, 0.0),
				HorizontalAlignment = HorizontalAlignment.Stretch,
				Effect = new DropShadowEffect
				{
					BlurRadius = 8.0,
					ShadowDepth = 0.0,
					Color = ((SolidColorBrush)FindResource("AccentBrush")).Color,
					Opacity = 0.6
				}
			};
			if (bdBorder.Child is Panel panel)
			{
				panel.Children.Insert(0, _insertLine);
			}
		}
	}

	private void RemoveInsertLine()
	{
		if (_insertLine == null)
		{
			return;
		}
		try
		{
			if (VisualTreeHelper.GetParent(_insertLine) is Panel panel)
			{
				panel.Children.Remove(_insertLine);
			}
		}
		catch
		{
		}
		_insertLine = null;
	}

	private void TrackItem_Drop(object sender, DragEventArgs e)
	{
		if (string.IsNullOrEmpty(_currentPlaylistName) || !(e.Data.GetData(typeof(Track)) is Track droppedTrack) || !(sender is ListBoxItem { DataContext: Track { IsSectionHeader: false, IsPlaylist: false } targetTrack } targetItem) || droppedTrack.VideoId == targetTrack.VideoId)
		{
			return;
		}
		int oldIndex = _tracks.IndexOf(droppedTrack);
		int newIndex = _tracks.IndexOf(targetTrack);
		if (oldIndex >= 0 && newIndex >= 0)
		{
			bool num = e.GetPosition(targetItem).Y > targetItem.ActualHeight / 2.0;
			_tracks.Move(oldIndex, newIndex);
			if (num && newIndex < _tracks.Count - 1 && oldIndex > newIndex)
			{
				_tracks.Move(newIndex, newIndex + 1);
			}
			List<Track> playlistTracks = _tracks.Where((Track t) => !t.IsSectionHeader && !t.IsPlaylist).ToList();
			_library.ReorderPlaylist(_currentPlaylistName, playlistTracks);
			RebuildPlaybackQueue();
		}
	}

	private void NavSettings_Click(object sender, RoutedEventArgs e)
	{
		HideLyricsPanel();
		_currentNavSection = "settings";
		_currentPlaylistName = null;
		UpdateNavHighlight();
		ContentHeader.Visibility = Visibility.Collapsed;
		TracksScroll.Visibility = Visibility.Collapsed;
		SettingsPanel.Visibility = Visibility.Visible;
		AnimateFadeIn(SettingsPanel, 0, 300);
		DiscordToggle.IsChecked = _discordEnabled;
		MinimizeToTrayToggle.IsChecked = _minimizeToTray;
		CacheLimitBox.Text = _cacheLimitMB.ToString();
		UpdateCacheInfo();
		UpdateHotkeyUI();
		if (GradientOverlay?.Background is LinearGradientBrush brush && brush.GradientStops.Count >= 3)
		{
			SettingsPreviewStop1.Color = brush.GradientStops[0].Color;
			SettingsPreviewStop2.Color = brush.GradientStops[1].Color;
			SettingsPreviewStop3.Color = brush.GradientStops[2].Color;
		}
		_updatingCustomAccent = true;
		if (CustomAccentHex != null)
		{
			CustomAccentHex.Text = _pendingAccent;
		}
		if (CustomAccentLightHex != null)
		{
			CustomAccentLightHex.Text = _pendingAccentLight;
		}
		// Sync HSV pickers with current accent so they don't fire stale events
		try
		{
			if (AccentPicker != null) AccentPicker.SelectedColor = ParseColor(_pendingAccent);
			if (AccentLightPicker != null) AccentLightPicker.SelectedColor = ParseColor(_pendingAccentLight);
		}
		catch { }
		_updatingCustomAccent = false;
		LoadSettingsBgPreview();
	}

	private void LoadSettingsBgPreview()
	{
		string bgPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicBox", "background.jpg");
		if (File.Exists(bgPath))
		{
			try
			{
				BitmapImage bmp = new BitmapImage();
				bmp.BeginInit();
				bmp.UriSource = new Uri(bgPath);
				bmp.CacheOption = BitmapCacheOption.OnLoad;
				bmp.EndInit();
				bmp.Freeze();
				SettingsBgPreviewImage.Source = bmp;
				SettingsBgPreviewText.Text = "";
			}
			catch
			{
			}
		}
		// Sync preview blur/darken with current values
		if (BgBlurSlider != null && SettingsBgPreviewBlur != null)
			SettingsBgPreviewBlur.Radius = BgBlurSlider.Value;
		if (BgDarkenSlider != null && SettingsBgPreviewDarken != null)
			SettingsBgPreviewDarken.Opacity = BgDarkenSlider.Value / 100.0;
	}

	private bool HideSettingsPanel()
	{
		if (_settingsDirty)
		{
			ShowUnsavedDialog();
			if (_unsavedDialogResult == 3) return false; // cancel
			if (_unsavedDialogResult == 1) SettingsApply_Click(null, null);
			_settingsDirty = false;
		}
		SettingsPanel.Visibility = Visibility.Collapsed;
		ContentHeader.Visibility = Visibility.Visible;
		TracksScroll.Visibility = Visibility.Visible;
		AnimateFadeIn(TracksScroll, 0, 250);
		AnimateFadeIn(ContentHeader, 0, 200);
		return true;
	}

	private void ShowUnsavedDialog()
	{
		_unsavedDialogResult = 0;
		UnsavedDialog.Visibility = Visibility.Visible;
		// Block until user responds
		var frame = new DispatcherFrame();
		UnsavedDialog.Tag = frame;
		Dispatcher.PushFrame(frame);
	}

	private void CloseUnsavedDialog()
	{
		UnsavedDialog.Visibility = Visibility.Collapsed;
		if (UnsavedDialog.Tag is DispatcherFrame frame)
			frame.Continue = false;
	}

	private void UnsavedSave_Click(object sender, RoutedEventArgs e)
	{
		_unsavedDialogResult = 1;
		CloseUnsavedDialog();
	}

	private void UnsavedDiscard_Click(object sender, RoutedEventArgs e)
	{
		_unsavedDialogResult = 2;
		CloseUnsavedDialog();
	}

	private void UnsavedCancel_Click(object sender, RoutedEventArgs e)
	{
		_unsavedDialogResult = 3;
		CloseUnsavedDialog();
	}

	private void DiscordToggle_Changed(object sender, RoutedEventArgs e)
	{
		DebounceToggle(() =>
		{
			_discordEnabled = DiscordToggle.IsChecked ?? true;
			if (_discordEnabled)
			{
				_discord.Connect();
				if (_isPlaying && _currentTrack != null && _audioReader != null)
				{
					_discord.SetListening(_currentTrack.Title, _currentTrack.ArtistName, (int)_audioReader.TotalTime.TotalSeconds, (int)_audioReader.CurrentTime.TotalSeconds, _currentTrack.ArtworkUrl, "https://soundcloud.com/" + _currentTrack.VideoId);
				}
			}
			else
			{
				_discord.Clear();
				_discord.Dispose();
			}
		});
	}

	private void RepeatButton_Click(object sender, RoutedEventArgs e)
	{
		_repeatEnabled = !_repeatEnabled;
		RepeatButton.ApplyTemplate();
		if (RepeatButton.Content is PackIcon icon)
		{
			icon.Foreground = (_repeatEnabled ? ((Brush)FindResource("AccentBrush")) : new SolidColorBrush(Color.FromArgb(byte.MaxValue, 136, 136, 136)));
		}
		SaveSettings();
	}

	private void ShuffleButton_Click(object sender, RoutedEventArgs e)
	{
		_shuffleEnabled = !_shuffleEnabled;
		UpdateShuffleIcon();
		RebuildPlaybackQueue();
		SaveSettings();
	}

	private void UpdateShuffleIcon()
	{
		ShuffleButton.ApplyTemplate();
		if (ShuffleButton.Content is PackIcon icon)
		{
			icon.Foreground = (_shuffleEnabled ? ((Brush)FindResource("AccentBrush")) : new SolidColorBrush(Color.FromArgb(byte.MaxValue, 136, 136, 136)));
		}
	}

	private void RebuildPlaybackQueue()
	{
		if (_currentTrack == null || _playbackQueue.Count == 0)
		{
			return;
		}
		_playbackQueue = _tracks.Where((Track t) => !t.IsSectionHeader && !t.IsPlaylist).ToList();
		if (_shuffleEnabled && _playbackQueue.Count > 1)
		{
			Track current = _playbackQueue.FirstOrDefault((Track t) => t.VideoId == _currentTrack.VideoId);
			_playbackQueue.Remove(current);
			Random rng = new Random();
			for (int i = _playbackQueue.Count - 1; i > 0; i--)
			{
				int j = rng.Next(i + 1);
				List<Track> playbackQueue = _playbackQueue;
				int index = i;
				List<Track> playbackQueue2 = _playbackQueue;
				int index2 = j;
				Track value = _playbackQueue[j];
				Track value2 = _playbackQueue[i];
				playbackQueue[index] = value;
				playbackQueue2[index2] = value2;
			}
			_playbackQueue.Insert(0, current);
			_playbackQueueIndex = 0;
		}
		else
		{
			_playbackQueueIndex = _playbackQueue.FindIndex((Track t) => t.VideoId == _currentTrack.VideoId);
			if (_playbackQueueIndex < 0)
			{
				_playbackQueueIndex = 0;
			}
		}
	}

	private void MinimizeToTrayToggle_Changed(object sender, RoutedEventArgs e)
	{
		if (base.IsLoaded)
		{
			DebounceToggle(() =>
			{
				_minimizeToTray = MinimizeToTrayToggle.IsChecked == true;
				TrayIcon.Visibility = ((!_minimizeToTray) ? Visibility.Collapsed : Visibility.Visible);
				SaveSettings();
			});
		}
	}

	private void TrayIcon_TrayLeftMouseDown(object sender, RoutedEventArgs e)
	{
		ShowFromTray();
	}

	private void TrayIcon_ShowWindow(object sender, RoutedEventArgs e)
	{
		ShowFromTray();
	}

	private void TrayIcon_ExitApp(object sender, RoutedEventArgs e)
	{
		_minimizeToTray = false;
		TrayIcon.Dispose();
		Application.Current.Shutdown();
	}

	internal void ShowFromTray()
	{
		Show();
		base.WindowState = WindowState.Normal;
		Activate();
	}

	private void UpdateTrayToolTip()
	{
		if (TrayIcon != null)
		{
			if (_currentTrack != null)
			{
				TrayIcon.ToolTipText = _currentTrack.Title + " — " + _currentTrack.ArtistName + " | SC Native";
			}
			else
			{
				TrayIcon.ToolTipText = "SC Native";
			}
		}
	}

	private void CacheLimitBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (base.IsLoaded && CacheLimitBox != null && long.TryParse(CacheLimitBox.Text, out var mb) && mb >= 10 && mb <= 10000)
		{
			_cacheLimitMB = mb;
			_trackCache.UpdateLimit(mb);
			UpdateCacheInfo();
			SaveSettings();
		}
	}

	private void ClearCache_Click(object sender, RoutedEventArgs e)
	{
		_trackCache.ClearCache();
		UpdateCacheInfo();
	}

	private void UpdateCacheInfo()
	{
		double sizeMB = (double)_trackCache.GetCacheSize() / 1048576.0;
		int count = _trackCache.GetCachedCount();
		if (CacheSizeText != null)
		{
			CacheSizeText.Text = $"{sizeMB:F0} МБ / {_cacheLimitMB} МБ";
		}
		if (CacheCountText != null)
		{
			CacheCountText.Text = $"Кешировано: {count} треков";
		}
	}

	private void RegisterDefaultHotkeys()
	{
		Dictionary<string, Action> callbacks = GetHotkeyCallbacks();
		foreach (KeyValuePair<string, HotkeyBinding> kvp in new Dictionary<string, HotkeyBinding>
		{
			["play_pause"] = new HotkeyBinding(Key.MediaPlayPause, ModifierKeys.None),
			["next"] = new HotkeyBinding(Key.MediaNextTrack, ModifierKeys.None),
			["prev"] = new HotkeyBinding(Key.MediaPreviousTrack, ModifierKeys.None),
			["volume_up"] = new HotkeyBinding(Key.VolumeUp, ModifierKeys.None),
			["volume_down"] = new HotkeyBinding(Key.VolumeDown, ModifierKeys.None),
			["mute"] = new HotkeyBinding(Key.VolumeMute, ModifierKeys.None),
			["repeat"] = new HotkeyBinding(Key.R, ModifierKeys.Control)
		})
		{
			HotkeyBinding binding = _hotkeyBindings.GetValueOrDefault(kvp.Key) ?? kvp.Value;
			_hotkeyBindings[kvp.Key] = binding;
			if (callbacks.TryGetValue(kvp.Key, out var cb))
			{
				_hotkeys.Register(kvp.Key, binding.Key, binding.Modifiers, cb);
			}
		}
	}

	private Dictionary<string, Action> GetHotkeyCallbacks()
	{
		return new Dictionary<string, Action>
		{
			["play_pause"] = delegate
			{
				PlayPauseButton_Click(this, null);
			},
			["next"] = delegate
			{
				NextButton_Click(this, null);
			},
			["prev"] = delegate
			{
				PrevButton_Click(this, null);
			},
			["volume_up"] = delegate
			{
				AdjustVolume(5.0);
			},
			["volume_down"] = delegate
			{
				AdjustVolume(-5.0);
			},
			["mute"] = ToggleMute,
			["repeat"] = delegate
			{
				RepeatButton_Click(this, null);
			}
		};
	}

	private void AdjustVolume(double delta)
	{
		double newVal = Math.Clamp(VolumeSlider.Value + delta, 0.0, 100.0);
		VolumeSlider.Value = newVal;
	}

	private void ToggleMute()
	{
		if (_isMuted)
		{
			VolumeSlider.Value = _volumeBeforeMute;
			_isMuted = false;
		}
		else
		{
			_volumeBeforeMute = VolumeSlider.Value;
			VolumeSlider.Value = 0.0;
			_isMuted = true;
		}
	}

	private void HotkeyBox_GotFocus(object sender, RoutedEventArgs e)
	{
		if (sender is TextBox tb)
		{
			tb.Text = "Нажмите клавишу...";
			tb.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#88FFFFFF"));
		}
	}

	private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
	{
		e.Handled = true;
		if (!(sender is TextBox tb))
		{
			return;
		}
		Key key = ((e.Key == Key.System) ? e.SystemKey : e.Key);
		if (((uint)(key - 70) <= 1u || (uint)(key - 116) <= 5u) ? true : false)
		{
			tb.Text = "Ctrl + Alt + Shift + ...";
			return;
		}
		ModifierKeys mods = ModifierKeys.None;
		if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl))
		{
			mods |= ModifierKeys.Control;
		}
		if (Keyboard.IsKeyDown(Key.LeftAlt) || Keyboard.IsKeyDown(Key.RightAlt))
		{
			mods |= ModifierKeys.Alt;
		}
		if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
		{
			mods |= ModifierKeys.Shift;
		}
		string action = tb.Tag?.ToString();
		if (!string.IsNullOrEmpty(action))
		{
			HotkeyBinding binding = new HotkeyBinding(key, mods);
			_hotkeyBindings[action] = binding;
			tb.Text = binding.ToString();
			tb.Foreground = new SolidColorBrush(Colors.White);
			if (GetHotkeyCallbacks().TryGetValue(action, out Action cb))
			{
				_hotkeys.Unregister(action);
				_hotkeys.Register(action, key, mods, cb);
			}
			SaveSettings();
			Keyboard.ClearFocus();
		}
	}

	private void ResetHotkeys_Click(object sender, RoutedEventArgs e)
	{
		_hotkeyBindings.Clear();
		_hotkeys.UnregisterAll();
		RegisterDefaultHotkeys();
		UpdateHotkeyUI();
		SaveSettings();
	}

	private void UpdateHotkeyUI()
	{
		foreach (KeyValuePair<string, TextBox> kvp in new Dictionary<string, TextBox>
		{
			["play_pause"] = HotkeyPlayPause,
			["next"] = HotkeyNext,
			["prev"] = HotkeyPrev,
			["volume_up"] = HotkeyVolUp,
			["volume_down"] = HotkeyVolDown,
			["mute"] = HotkeyMute,
			["repeat"] = HotkeyRepeat
		})
		{
			if (kvp.Value != null)
			{
				if (_hotkeys.Bindings.TryGetValue(kvp.Key, out HotkeyBinding binding))
				{
					kvp.Value.Text = binding.ToString();
					kvp.Value.Foreground = new SolidColorBrush(Colors.White);
				}
				else
				{
					kvp.Value.Text = "—";
					kvp.Value.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#66FFFFFF"));
				}
			}
		}
	}

	private void SetSettingsPreview(Color c1, Color c2, Color c3)
	{
		_settingsDirty = true;
		SettingsPreviewStop1.Color = c1;
		SettingsPreviewStop2.Color = c2;
		SettingsPreviewStop3.Color = c3;
	}

	private void SetPendingAccent(string accent, string accentLight)
	{
		_pendingAccent = accent;
		_pendingAccentLight = accentLight;
		_settingsDirty = true;
		// Update the theme preview bar to reflect the new accent color
		try
		{
			Color ac = ParseColor(accent);
			// Blend accent into the middle stop so the preview shows the new color
			Color midBase = SettingsPreviewStop2.Color;
			byte r = (byte)((midBase.R + ac.R) / 2);
			byte g = (byte)((midBase.G + ac.G) / 2);
			byte b = (byte)((midBase.B + ac.B) / 2);
			SettingsPreviewStop2.Color = Color.FromArgb(0xFF, r, g, b);
		}
		catch { }
	}

	private static Color ParseColor(string hex)
	{
		try
		{
			return (Color)ColorConverter.ConvertFromString(hex);
		}
		catch
		{
			return Color.FromArgb(byte.MaxValue, byte.MaxValue, 122, 0);
		}
	}

	private void ApplyAccentColors(string accent, string accentLight)
	{
		Color ac = ParseColor(accent);
		Color acl = ParseColor(accentLight);
		base.Resources["AccentColor"] = ac;
		base.Resources["AccentLightColor"] = acl;
		if (SettingsHeroBrush != null && SettingsHeroBrush.GradientStops.Count >= 2)
		{
			SettingsHeroBrush.GradientStops[0].Color = acl;
			SettingsHeroBrush.GradientStops[1].Color = ac;
		}
		UpdateTemplateGradient(CreatePlaylistTopBtn, acl, ac);
		UpdateTemplateGradient(SettingsApplyBtn, acl, ac);
		if (FindVisualChild<Border>((DependencyObject)(((object)SettingsPanel) ?? ((object)this)), "SettingsHeroIconBorder")?.Background is RadialGradientBrush rgb && rgb.GradientStops.Count >= 2)
		{
			rgb.GradientStops[0].Color = acl;
			rgb.GradientStops[1].Color = ac;
		}
	}

	private void UpdateTemplateGradient(Button btn, Color lightColor, Color accentColor)
	{
		if (btn != null)
		{
			btn.ApplyTemplate();
			if ((btn.Template?.FindName("Bd", btn) as Border)?.Background is LinearGradientBrush lgb && lgb.GradientStops.Count >= 2)
			{
				lgb.GradientStops[0].Color = lightColor;
				lgb.GradientStops[1].Color = accentColor;
			}
		}
	}

	private static T FindVisualChild<T>(DependencyObject parent, string name = null) where T : FrameworkElement
	{
		if (parent == null)
		{
			return null;
		}
		int count = VisualTreeHelper.GetChildrenCount(parent);
		for (int i = 0; i < count; i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, i);
			if (child is T fe && (name == null || fe.Name == name))
			{
				return fe;
			}
			T result = FindVisualChild<T>(child, name);
			if (result != null)
			{
				return result;
			}
		}
		return null;
	}

	private void Dark_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 13, 13, 13), Color.FromArgb(byte.MaxValue, 26, 26, 46), Color.FromArgb(byte.MaxValue, 13, 13, 13));
		SetPendingAccent("#FFFF7A00", "#FFFF9E2E");
	}

	private void Blue_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 10, 10, 30), Color.FromArgb(byte.MaxValue, 26, 26, 78), Color.FromArgb(byte.MaxValue, 10, 10, 30));
		SetPendingAccent("#FF4A8FFF", "#FF7AB0FF");
	}

	private void Purple_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 15, 5, 30), Color.FromArgb(byte.MaxValue, 45, 27, 105), Color.FromArgb(byte.MaxValue, 15, 5, 30));
		SetPendingAccent("#FF9B5BFF", "#FFB58AFF");
	}

	private void Burgundy_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 26, 5, 13), Color.FromArgb(byte.MaxValue, 61, 13, 26), Color.FromArgb(byte.MaxValue, 26, 5, 13));
		SetPendingAccent("#FFE0466F", "#FFFF6E94");
	}

	private void Green_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 5, 20, 10), Color.FromArgb(byte.MaxValue, 13, 43, 26), Color.FromArgb(byte.MaxValue, 5, 20, 10));
		SetPendingAccent("#FF4ECCA3", "#FF74E0BA");
	}

	private void Red_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 20, 5, 5), Color.FromArgb(byte.MaxValue, 43, 13, 13), Color.FromArgb(byte.MaxValue, 20, 5, 5));
		SetPendingAccent("#FFFF5252", "#FFFF7A7A");
	}

	private void Rose_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 26, 5, 15), Color.FromArgb(byte.MaxValue, 61, 13, 34), Color.FromArgb(byte.MaxValue, 26, 5, 15));
		SetPendingAccent("#FFF06292", "#FFFF8AB0");
	}

	private void Cyan_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 5, 20, 20), Color.FromArgb(byte.MaxValue, 13, 43, 43), Color.FromArgb(byte.MaxValue, 5, 20, 20));
		SetPendingAccent("#FF26C6DA", "#FF67DAE8");
	}

	private void Amber_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 26, 16, 5), Color.FromArgb(byte.MaxValue, 61, 43, 13), Color.FromArgb(byte.MaxValue, 26, 16, 5));
		SetPendingAccent("#FFFFB300", "#FFFFCA28");
	}

	private void Mint_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 5, 26, 15), Color.FromArgb(byte.MaxValue, 13, 61, 34), Color.FromArgb(byte.MaxValue, 5, 26, 15));
		SetPendingAccent("#FF69F0AE", "#FF9CF5C8");
	}

	private void Lavender_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 15, 5, 32), Color.FromArgb(byte.MaxValue, 45, 26, 78), Color.FromArgb(byte.MaxValue, 15, 5, 32));
		SetPendingAccent("#FFB388FF", "#FFD1B0FF");
	}

	private void Ocean_Click(object sender, RoutedEventArgs e)
	{
		SetSettingsPreview(Color.FromArgb(byte.MaxValue, 5, 10, 26), Color.FromArgb(byte.MaxValue, 13, 26, 61), Color.FromArgb(byte.MaxValue, 5, 10, 26));
		SetPendingAccent("#FF448AFF", "#FF72A9FF");
	}

	private void CustomTheme_Click(object sender, RoutedEventArgs e)
	{
		CustomPalettePanel.Visibility = CustomPalettePanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
	}

	private void AccentSwatch_Click(object sender, RoutedEventArgs e)
	{
		AccentPickerPopup.IsOpen = true;
	}

	private void AccentLightSwatch_Click(object sender, RoutedEventArgs e)
	{
		AccentLightPickerPopup.IsOpen = true;
	}

	private void AccentPicker_SelectedColorChanged(object sender, RoutedPropertyChangedEventArgs<Color> e)
	{
		if (_updatingCustomAccent) return;
		_updatingCustomAccent = true;
		Color c = e.NewValue;
		CustomAccentSwatch.Background = new SolidColorBrush(c);
		CustomAccentHex.Text = c.ToString();
		SetPendingAccent(CustomAccentHex.Text, CustomAccentLightHex.Text);
		_updatingCustomAccent = false;
	}

	private void AccentLightPicker_SelectedColorChanged(object sender, RoutedPropertyChangedEventArgs<Color> e)
	{
		if (_updatingCustomAccent) return;
		_updatingCustomAccent = true;
		Color c = e.NewValue;
		CustomAccentLightSwatch.Background = new SolidColorBrush(c);
		CustomAccentLightHex.Text = c.ToString();
		SetPendingAccent(CustomAccentHex.Text, CustomAccentLightHex.Text);
		_updatingCustomAccent = false;
	}

	private void AnimationsToggle_Changed(object sender, RoutedEventArgs e)
	{
		// Animation toggle is saved in settings via debounce
		DebounceToggle(() =>
		{
			_animationsEnabled = AnimationsToggle.IsChecked == true;
			SaveSettings();
		});
	}

	/// <summary>
	/// Debounces toggle switch changes to prevent state desync when spammed.
	/// Only the final state after rapid clicks is processed.
	/// </summary>
	private void DebounceToggle(Action action)
	{
		_toggleDebounceTimer?.Stop();
		_toggleDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
		_toggleDebounceTimer.Tick += (s, e) =>
		{
			_toggleDebounceTimer.Stop();
			action();
		};
		_toggleDebounceTimer.Start();
	}

	private void CustomAccentHex_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (_updatingCustomAccent)
		{
			return;
		}
		_updatingCustomAccent = true;
		try
		{
			Color c = (Color)ColorConverter.ConvertFromString(CustomAccentHex.Text);
			CustomAccentSwatch.Background = new SolidColorBrush(c);
			SetPendingAccent(CustomAccentHex.Text, CustomAccentLightHex.Text);
		}
		catch
		{
		}
		_updatingCustomAccent = false;
	}

	private void CustomAccentLightHex_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (_updatingCustomAccent)
		{
			return;
		}
		_updatingCustomAccent = true;
		try
		{
			Color c = (Color)ColorConverter.ConvertFromString(CustomAccentLightHex.Text);
			CustomAccentLightSwatch.Background = new SolidColorBrush(c);
			SetPendingAccent(CustomAccentHex.Text, CustomAccentLightHex.Text);
		}
		catch
		{
		}
		_updatingCustomAccent = false;
	}

	private void CustomThemeApply_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string accentHex = CustomAccentHex.Text;
			string lightHex = CustomAccentLightHex.Text;
			ColorConverter.ConvertFromString(accentHex);
			ColorConverter.ConvertFromString(lightHex);
			SetPendingAccent(accentHex, lightHex);
		}
		catch
		{
			MessageBox.Show("Неверный формат цвета. Пример: #FF7A00", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
	}

	private void ChooseBackground_Click(object sender, RoutedEventArgs e)
	{
		OpenFileDialog dialog = new OpenFileDialog
		{
			Title = "Выбрать фоновое изображение",
			Filter = "Изображения|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Все файлы|*.*"
		};
		if (dialog.ShowDialog() == true)
		{
			_settingsBgImagePath = dialog.FileName;
			_settingsRemoveBg = false;
			_settingsDirty = true;
			try
			{
				BitmapImage bmp = new BitmapImage();
				bmp.BeginInit();
				bmp.UriSource = new Uri(dialog.FileName);
				bmp.CacheOption = BitmapCacheOption.OnLoad;
				bmp.EndInit();
				bmp.Freeze();
				SettingsBgPreviewImage.Source = bmp;
				SettingsBgPreviewText.Text = "";
			}
			catch
			{
				SettingsBgPreviewText.Text = "Ошибка загрузки";
			}
		}
	}

	private void RemoveBackground_Click(object sender, RoutedEventArgs e)
	{
		_settingsRemoveBg = true;
		_settingsBgImagePath = null;
		_settingsDirty = true;
		SettingsBgPreviewImage.Source = null;
		SettingsBgPreviewText.Text = "Фон убран";
	}

	private void SettingsApply_Click(object sender, RoutedEventArgs e)
	{
		// Only update gradient if user explicitly clicked a theme card (preview stops differ from current)
		if (GradientOverlay?.Background is LinearGradientBrush currentBrush && currentBrush.GradientStops.Count >= 3)
		{
			bool themeChanged = SettingsPreviewStop1.Color != currentBrush.GradientStops[0].Color
				|| SettingsPreviewStop2.Color != currentBrush.GradientStops[1].Color
				|| SettingsPreviewStop3.Color != currentBrush.GradientStops[2].Color;

			if (themeChanged)
			{
				GradientOverlay.Background = new LinearGradientBrush
				{
					StartPoint = new Point(0, 0),
					EndPoint = new Point(1, 1),
					GradientStops = { new GradientStop(SettingsPreviewStop1.Color, 0), new GradientStop(SettingsPreviewStop2.Color, 0.5), new GradientStop(SettingsPreviewStop3.Color, 1) }
				};
			}
		}
		ApplyAccentColors(_pendingAccent, _pendingAccentLight);
		_bgBlurRadius = ((BgBlurSlider != null) ? BgBlurSlider.Value : 0.0);
		_bgDarken = ((BgDarkenSlider != null) ? (BgDarkenSlider.Value / 100.0) : 0.5);
		if (!string.IsNullOrEmpty(_settingsBgImagePath))
		{
			try
			{
				string text = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicBox");
				Directory.CreateDirectory(text);
				string destPath = System.IO.Path.Combine(text, "background.jpg");
				File.Copy(_settingsBgImagePath, destPath, overwrite: true);
			}
			catch
			{
			}
			_settingsBgImagePath = null;
		}
		else if (_settingsRemoveBg)
		{
			try
			{
				string bgPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicBox", "background.jpg");
				if (File.Exists(bgPath))
				{
					File.Delete(bgPath);
				}
			}
			catch
			{
			}
			_settingsRemoveBg = false;
		}
		LoadBackgroundImage();
		SaveSettings();
		_settingsDirty = false;
	}

	private void BgBlurSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (BgBlurValue != null)
		{
			BgBlurValue.Text = $"{(int)e.NewValue}px";
			_settingsDirty = true;
		}
		if (SettingsBgPreviewBlur != null)
			SettingsBgPreviewBlur.Radius = e.NewValue;
	}

	private void BgDarkenSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (BgDarkenValue != null)
		{
			BgDarkenValue.Text = $"{(int)e.NewValue}%";
			_settingsDirty = true;
		}
		if (SettingsBgPreviewDarken != null)
			SettingsBgPreviewDarken.Opacity = e.NewValue / 100.0;
	}

	private void BugReportButton_Click(object sender, RoutedEventArgs e)
	{
		BugReportDialog bugReportDialog = new BugReportDialog();
		bugReportDialog.Owner = this;
		bugReportDialog.ShowDialog();
	}

	private void SuggestButton_Click(object sender, RoutedEventArgs e)
	{
		SuggestDialog suggestDialog = new SuggestDialog();
		suggestDialog.Owner = this;
		suggestDialog.ShowDialog();
	}

	private void SpotifyImportButton_Click(object sender, RoutedEventArgs e)
	{
		new CsvImportWindow().ShowDialog();
	}

	private void CreatePlaylistButton_Click(object sender, RoutedEventArgs e)
	{
		CreatePlaylistDialog dialog = new CreatePlaylistDialog
		{
			Owner = this
		};
		if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.PlaylistName))
		{
			_library.CreatePlaylist(dialog.PlaylistName);
		}
	}

	private void AddLocalMusic_Click(object sender, RoutedEventArgs e)
	{
		OpenFileDialog dialog = new OpenFileDialog
		{
			Title = "Выберите музыкальные файлы",
			Filter = "Аудио файлы|*.mp3;*.wav;*.flac;*.ogg;*.m4a;*.aac;*.wma|Все файлы|*.*",
			Multiselect = true
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		string[] fileNames = dialog.FileNames;
		foreach (string filePath in fileNames)
		{
			try
			{
				string fileName = System.IO.Path.GetFileNameWithoutExtension(filePath);
				System.IO.Path.GetExtension(filePath).ToLower();
				Track track = new Track
				{
					VideoId = $"local_{Guid.NewGuid():N}",
					Title = fileName,
					ArtistName = "Локальный файл",
					DurationSeconds = 0,
					ArtworkUrl = ""
				};
				try
				{
					using MediaFoundationReader reader = new MediaFoundationReader(filePath);
					track.DurationSeconds = (int)reader.TotalTime.TotalSeconds;
				}
				catch
				{
				}
				track.LocalFilePath = filePath;
				_library.AddLike(track);
				AddTrack(track);
			}
			catch (Exception ex)
			{
				MessageBox.Show("Не удалось добавить " + filePath + ": " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
		}
	}

	private Slider[] GetEqSliders()
	{
		return new Slider[10] { EqSlider0, EqSlider1, EqSlider2, EqSlider3, EqSlider4, EqSlider5, EqSlider6, EqSlider7, EqSlider8, EqSlider9 };
	}

	private TextBlock[] GetEqValues()
	{
		return new TextBlock[10] { EqVal0, EqVal1, EqVal2, EqVal3, EqVal4, EqVal5, EqVal6, EqVal7, EqVal8, EqVal9 };
	}

	private static string FormatDb(float val)
	{
		if (val != 0f)
		{
			if (val > 0f)
			{
				return $"+{val:0}";
			}
			return $"{val:0}";
		}
		return "0";
	}

	private void EqButton_Click(object sender, RoutedEventArgs e)
	{
		EqPopup.IsOpen = !EqPopup.IsOpen;
	}

	private void LyricsButton_Click(object sender, RoutedEventArgs e)
	{
		if (_currentTrack != null)
		{
			ShowLyricsPanel();
		}
	}

	private void LyricsBack_Click(object sender, RoutedEventArgs e)
	{
		HideLyricsPanel();
	}

	private void ShowLyricsPanel()
	{
		if (_currentTrack != null)
		{
			_settingsWasOpenBeforeLyrics = SettingsPanel.Visibility == Visibility.Visible;
			SettingsPanel.Visibility = Visibility.Collapsed;
			ContentHeader.Visibility = Visibility.Collapsed;
			TracksScroll.Visibility = Visibility.Collapsed;
			LyricsPanel.Visibility = Visibility.Visible;
			LyricsTitle.Text = _currentTrack.Title;
			LyricsArtist.Text = _currentTrack.ArtistName;
			LyricsArtwork.Source = PlayerArtwork.Source;
			LyricsArtworkPlaceholder.Visibility = ((PlayerArtwork.Source != null) ? Visibility.Collapsed : Visibility.Visible);
			UpdateLyricsPlayPause();
			_lyricsSyncTimer?.Stop();
			_lyricsLines.Clear();
			_lyricsBlocks.Clear();
			_lyricsCurrentLine = -1;
			LyricsSyncedPanel.Children.Clear();
			LyricsPlainText.Text = "";
			LyricsSyncedScroll.Visibility = Visibility.Collapsed;
			LyricsPlainScroll.Visibility = Visibility.Collapsed;
			LyricsNotFoundPanel.Visibility = Visibility.Collapsed;
			LyricsLoadingPanel.Visibility = Visibility.Visible;
			StartLyricsOrbs();
			LoadLyricsAsync(_currentTrack.ArtistName, _currentTrack.Title);
		}
	}

	private void HideLyricsPanel()
	{
		StopLyricsOrbs();
		_lyricsSyncTimer?.Stop();
		LyricsPanel.Visibility = Visibility.Collapsed;
		if (_settingsWasOpenBeforeLyrics)
		{
			// Return to settings panel — hide content, show settings
			ContentHeader.Visibility = Visibility.Collapsed;
			TracksScroll.Visibility = Visibility.Collapsed;
			SettingsPanel.Visibility = Visibility.Visible;
			_settingsWasOpenBeforeLyrics = false;
		}
		else
		{
			ContentHeader.Visibility = Visibility.Visible;
			TracksScroll.Visibility = Visibility.Visible;
		}
	}

	private void UpdateLyricsPlayPause()
	{
		LyricsPlayBtn.ApplyTemplate();
		System.Windows.Shapes.Path playIcon = LyricsPlayBtn.Template.FindName("LPlayIcon", LyricsPlayBtn) as System.Windows.Shapes.Path;
		StackPanel pauseIcon = LyricsPlayBtn.Template.FindName("LPauseIcon", LyricsPlayBtn) as StackPanel;
		if (playIcon != null)
		{
			playIcon.Visibility = (_isPlaying ? Visibility.Collapsed : Visibility.Visible);
		}
		if (pauseIcon != null)
		{
			pauseIcon.Visibility = ((!_isPlaying) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private async Task LoadLyricsAsync(string artist, string title)
	{
		LyricsLoadingPanel.Visibility = Visibility.Visible;
		LyricsNotFoundPanel.Visibility = Visibility.Collapsed;
		LyricsSyncedScroll.Visibility = Visibility.Collapsed;
		LyricsPlainScroll.Visibility = Visibility.Collapsed;
		_lyricsLines.Clear();
		_lyricsBlocks.Clear();
		_lyricsCurrentLine = -1;
		_lyricsSynced = false;
		_lyricsSyncTimer?.Stop();
		string plain = null;
		string synced = null;
		string trackId = _currentTrack?.VideoId ?? "";
		if (!string.IsNullOrEmpty(trackId) && _lyricsCache.Exists(trackId))
		{
			if (_lyricsCache.IsNotFound(trackId))
			{
				LyricsLoadingPanel.Visibility = Visibility.Collapsed;
				LyricsNotFoundPanel.Visibility = Visibility.Visible;
				return;
			}
			(string, string)? cached = _lyricsCache.Get(trackId);
			if (cached.HasValue)
			{
				plain = cached.Value.Item1;
				synced = cached.Value.Item2;
			}
		}
		if (string.IsNullOrEmpty(plain))
		{
			(plain, synced) = await _lyricsService.SearchAsync(artist, title);
			if (!string.IsNullOrEmpty(trackId))
			{
				if (!string.IsNullOrEmpty(plain))
				{
					_lyricsCache.Put(trackId, plain, synced);
				}
				else
				{
					_lyricsCache.MarkNotFound(trackId);
				}
			}
		}
		LyricsLoadingPanel.Visibility = Visibility.Collapsed;
		if (string.IsNullOrEmpty(plain))
		{
			LyricsNotFoundPanel.Visibility = Visibility.Visible;
			return;
		}
		if (!string.IsNullOrEmpty(synced))
		{
			List<(TimeSpan, string)> lines = ParseLrc(synced);
			if (lines.Count > 0)
			{
				_lyricsLines = lines;
				_lyricsSynced = true;
				BuildSyncedLyricsUI();
				LyricsSyncedScroll.Visibility = Visibility.Visible;
				_lyricsSyncTimer = new DispatcherTimer
				{
					Interval = TimeSpan.FromMilliseconds(200.0)
				};
				_lyricsSyncTimer.Tick += LyricsSyncTimer_Tick;
				_lyricsSyncTimer.Start();
				return;
			}
		}
		LyricsPlainText.Text = plain;
		LyricsPlainScroll.Visibility = Visibility.Visible;
	}

	private static List<(TimeSpan Time, string Text)> ParseLrc(string lrc)
	{
		List<(TimeSpan, string)> lines = new List<(TimeSpan, string)>();
		Regex regex = new Regex("\\[(\\d{1,3}):(\\d{2})(?:[.:]\\d{1,3})?\\](.*)");
		string[] array = lrc.Split('\n');
		foreach (string rawLine in array)
		{
			Match match = regex.Match(rawLine.Trim());
			if (match.Success)
			{
				int minutes = int.Parse(match.Groups[1].Value);
				int seconds = int.Parse(match.Groups[2].Value);
				string text = match.Groups[3].Value.Trim();
				TimeSpan time = TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
				lines.Add((time, text));
			}
		}
		return lines;
	}

	private void BuildSyncedLyricsUI()
	{
		LyricsSyncedPanel.Children.Clear();
		_lyricsBlocks.Clear();
		LyricsSyncedPanel.Children.Add(new Border
		{
			Height = 140.0
		});
		Color inactiveClr = Color.FromArgb(85, byte.MaxValue, byte.MaxValue, byte.MaxValue);
		for (int i = 0; i < _lyricsLines.Count; i++)
		{
			(TimeSpan, string) line = _lyricsLines[i];
			int lineIndex = i;
			SolidColorBrush brush = new SolidColorBrush(inactiveClr);
			brush.Freeze();
			TextBlock tb = new TextBlock
			{
				Text = line.Item2,
				FontSize = 14.0,
				Foreground = brush,
				HorizontalAlignment = HorizontalAlignment.Center,
				TextAlignment = TextAlignment.Center,
				Margin = new Thickness(0.0, 6.0, 0.0, 6.0),
				Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 500.0,
				Cursor = Cursors.Hand
			};
			tb.MouseLeftButtonDown += delegate
			{
				if (lineIndex >= 0 && lineIndex < _lyricsLines.Count)
				{
					if (_audioReader != null)
					{
						_audioReader.CurrentTime = _lyricsLines[lineIndex].Time;
						if (_discordEnabled)
						{
							_discord.SeekTo((int)_audioReader.CurrentTime.TotalSeconds, (int)_audioReader.TotalTime.TotalSeconds);
						}
					}
					_lyricsCurrentLine = lineIndex;
					UpdateLyricsHighlightAnimated();
				}
			};
			_lyricsBlocks.Add(tb);
			LyricsSyncedPanel.Children.Add(tb);
		}
		LyricsSyncedPanel.Children.Add(new Border
		{
			Height = 240.0
		});
	}

	private void LyricsSyncTimer_Tick(object? sender, EventArgs e)
	{
		if (_lyricsLines.Count == 0)
		{
			return;
		}
		TimeSpan? pos = _audioReader?.CurrentTime;
		if (!pos.HasValue)
		{
			return;
		}
		TimeSpan time = pos.Value;
		int newIndex = -1;
		for (int i = _lyricsLines.Count - 1; i >= 0; i--)
		{
			if (_lyricsLines[i].Time <= time)
			{
				newIndex = i;
				break;
			}
		}
		if (newIndex != _lyricsCurrentLine)
		{
			_lyricsCurrentLine = newIndex;
			UpdateLyricsHighlightAnimated();
			LyricsAutoScroll();
		}
	}

	private void StartLyricsOrbs()
	{
		if (OrbsCanvas == null) return;
		StopLyricsOrbs();
		var colors = new[] { "#FFCC7B3A", "#FFE08830", "#FFB36B2A", "#FFD4944A" };
		var bases = new[] { (-0.08, 0.15), (1.05, 0.10), (0.85, 0.85), (-0.05, 0.90) };
		for (int i = 0; i < 4; i++)
		{
			var color = (Color)ColorConverter.ConvertFromString(colors[i]);
			var orb = new Ellipse
			{
				Width = 240 + _orbsRand.Next(80),
				Height = 240 + _orbsRand.Next(80),
				Fill = new SolidColorBrush(color),
				Opacity = 0.35 + _orbsRand.NextDouble() * 0.15,
				Effect = new BlurEffect { Radius = 120 + _orbsRand.Next(40) },
				RenderTransform = new TranslateTransform()
			};
			OrbsCanvas.Children.Add(orb);
			_orbs.Add(orb);
		}
		_orbsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
		_orbsTimer.Tick += OrbsTick;
		_orbsTimer.Start();
	}

	private void OrbsTick(object? sender, EventArgs e)
	{
		double t = Environment.TickCount / 1000.0;
		double w = OrbsCanvas.ActualWidth;
		double h = OrbsCanvas.ActualHeight;
		if (w <= 0 || h <= 0) return;
		var bases = new[] { (-0.08, 0.15), (1.05, 0.10), (0.85, 0.85), (-0.05, 0.90) };
		for (int i = 0; i < _orbs.Count; i++)
		{
			var orb = _orbs[i];
			var tf = (TranslateTransform)orb.RenderTransform;
			double speed = 0.03 + i * 0.008;
			double phase = i * 2.1;
			double cx = bases[i].Item1 * w;
			double cy = bases[i].Item2 * h;
			double drift = 20 + i * 5;
			tf.X = cx + Math.Sin(t * speed + phase) * drift;
			tf.Y = cy + Math.Cos(t * speed * 0.7 + phase) * drift;
		}
	}

	private void StopLyricsOrbs()
	{
		_orbsTimer?.Stop();
		_orbsTimer = null;
		_orbs.Clear();
		if (OrbsCanvas != null) OrbsCanvas.Children.Clear();
	}

	private void UpdateLyricsHighlightAnimated()
	{
		for (int i = 0; i < _lyricsBlocks.Count; i++)
		{
			TextBlock textBlock = _lyricsBlocks[i];
			Color targetClr;
			double targetSize;
			FontWeight targetWeight;

			textBlock.Effect = null;
			if (i == _lyricsCurrentLine)
			{
				targetClr = _lyricsActiveClr;
				targetSize = 16.0;
				targetWeight = FontWeights.SemiBold;
			}
			else if (_lyricsCurrentLine >= 0 && Math.Abs(i - _lyricsCurrentLine) <= 2)
			{
				targetClr = _lyricsNearClr;
				targetSize = 14.0;
				targetWeight = FontWeights.Normal;
			}
			else
			{
				targetClr = _lyricsInactiveClr;
				targetSize = 14.0;
				targetWeight = FontWeights.Normal;
			}
			AnimateLyricsColor(textBlock, targetClr);
			AnimateLyricsFontSize(textBlock, targetSize);
			textBlock.FontWeight = targetWeight;
		}
	}

	private static void AnimateLyricsColor(TextBlock tb, Color target)
	{
		SolidColorBrush brush = tb.Foreground as SolidColorBrush;
		if (brush != null)
		{
			if (brush.IsFrozen)
			{
				brush = (SolidColorBrush)(tb.Foreground = brush.Clone());
			}
			Color current = brush.Color;
			if (!(current == target))
			{
				ColorAnimation anim = new ColorAnimation(current, target, _lyricsColorDur)
				{
					FillBehavior = FillBehavior.HoldEnd,
					EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
				};
				brush.BeginAnimation(SolidColorBrush.ColorProperty, anim);
			}
		}
	}

	private static void AnimateLyricsFontSize(TextBlock tb, double target)
	{
		double current = tb.FontSize;
		if (!(Math.Abs(current - target) < 0.1))
		{
			DoubleAnimation anim = new DoubleAnimation(current, target, _lyricsSizeDur)
			{
				FillBehavior = FillBehavior.HoldEnd,
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
			};
			tb.BeginAnimation(TextBlock.FontSizeProperty, anim);
		}
	}

	private void LyricsAutoScroll()
	{
		if (_lyricsCurrentLine >= 0 && _lyricsCurrentLine < _lyricsBlocks.Count)
		{
			TextBlock activeBlock = _lyricsBlocks[_lyricsCurrentLine];
			double targetOffset = activeBlock.TransformToAncestor(LyricsSyncedPanel).Transform(new Point(0.0, 0.0)).Y - LyricsSyncedScroll.ActualHeight / 2.0 + activeBlock.ActualHeight / 2.0;
			if (targetOffset < 0.0)
			{
				targetOffset = 0.0;
			}
			double currentOffset = LyricsSyncedScroll.VerticalOffset;
			AnimateLyricsScroll(currentOffset, targetOffset);
		}
	}

	private void AnimateLyricsScroll(double from, double to)
	{
		DateTime startTime = DateTime.Now;
		TimeSpan duration = TimeSpan.FromMilliseconds(500.0);
		base.Dispatcher.BeginInvoke(new Action(tick), DispatcherPriority.Background);
		void tick()
		{
			double elapsed = (DateTime.Now - startTime).TotalMilliseconds;
			double progress = Math.Min(1.0, elapsed / duration.TotalMilliseconds);
			double eased = 1.0 - Math.Pow(1.0 - progress, 3.0);
			double offset = from + (to - from) * eased;
			LyricsSyncedScroll.ScrollToVerticalOffset(offset);
			if (progress < 1.0)
			{
				base.Dispatcher.BeginInvoke(new Action(tick), DispatcherPriority.Background);
			}
		}
	}

	private void EqSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		Slider[] sliders = GetEqSliders();
		TextBlock[] values = GetEqValues();
		for (int i = 0; i < 10; i++)
		{
			_eqGains[i] = (float)sliders[i].Value;
			_eqProvider?.UpdateBand(i, _eqGains[i]);
			values[i].Text = FormatDb(_eqGains[i]);
		}
	}

	private void ApplyEqPreset(float[] gains)
	{
		Slider[] sliders = GetEqSliders();
		TextBlock[] values = GetEqValues();
		for (int i = 0; i < 10; i++)
		{
			_eqGains[i] = gains[i];
			sliders[i].Value = gains[i];
			_eqProvider?.UpdateBand(i, gains[i]);
			values[i].Text = FormatDb(gains[i]);
		}
	}

	private void EqReset_Click(object sender, RoutedEventArgs e)
	{
		ApplyEqPreset(new float[10]);
	}

	private void EqPreset_Flat(object sender, RoutedEventArgs e)
	{
		ApplyEqPreset(new float[10]);
	}

	private void EqPreset_Bass(object sender, RoutedEventArgs e)
	{
		ApplyEqPreset(new float[10] { 8f, 6f, 4f, 2f, 0f, 0f, 0f, 0f, 0f, 0f });
	}

	private void EqPreset_Treble(object sender, RoutedEventArgs e)
	{
		ApplyEqPreset(new float[10] { 0f, 0f, 0f, 0f, 0f, 2f, 4f, 6f, 8f, 8f });
	}

	private void EqPreset_Vocal(object sender, RoutedEventArgs e)
	{
		ApplyEqPreset(new float[10] { -2f, 0f, 2f, 6f, 6f, 4f, 2f, 0f, -2f, -4f });
	}

	private void EqPreset_Loud(object sender, RoutedEventArgs e)
	{
		ApplyEqPreset(new float[10] { 4f, 3f, 1f, -1f, -2f, 0f, 2f, 4f, 5f, 6f });
	}

}

// ═══ Вспомогательные классы ═══

public class Track : INotifyPropertyChanged
{
	public string VideoId { get; set; } = "";
	public string Title { get; set; } = "";
	public string ArtistName { get; set; } = "";
	public string ArtworkUrl { get; set; } = "";
	public string Genre { get; set; } = "";
	public int DurationSeconds { get; set; }
	public bool IsPlaylist { get; set; }
	public bool IsSectionHeader { get; set; }
	public string? LocalFilePath { get; set; }
	public long PlaybackCount { get; set; }

	[Newtonsoft.Json.JsonIgnore]
	public string PlaybackCountFormatted
	{
		get
		{
			if (PlaybackCount >= 1_000_000) return $"{PlaybackCount / 1_000_000.0:F1}M";
			if (PlaybackCount >= 1_000) return $"{PlaybackCount / 1_000.0:F1}K";
			if (PlaybackCount > 0) return PlaybackCount.ToString();
			return "";
		}
	}

	[Newtonsoft.Json.JsonIgnore]
	public string DurationFormatted => DurationSeconds >= 3600
		? TimeSpan.FromSeconds(DurationSeconds).ToString(@"h\:mm\:ss")
		: TimeSpan.FromSeconds(DurationSeconds).ToString(@"m\:ss");

	[Newtonsoft.Json.JsonIgnore]
	private BitmapImage? _artwork;
	[Newtonsoft.Json.JsonIgnore]
	public BitmapImage? Artwork
	{
		get => _artwork;
		set { _artwork = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Artwork))); }
	}

	[Newtonsoft.Json.JsonIgnore]
	private bool _isLiked;
	[Newtonsoft.Json.JsonIgnore]
	public bool IsLiked
	{
		get => _isLiked;
		set { _isLiked = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLiked))); }
	}

	[Newtonsoft.Json.JsonIgnore]
	private bool _isCurrentlyPlaying;
	[Newtonsoft.Json.JsonIgnore]
	public bool IsCurrentlyPlaying
	{
		get => _isCurrentlyPlaying;
		set { _isCurrentlyPlaying = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsCurrentlyPlaying))); }
	}

	[Newtonsoft.Json.JsonIgnore]
	private bool _isInPlaylist;
	[Newtonsoft.Json.JsonIgnore]
	public bool IsInPlaylist
	{
		get => _isInPlaylist;
		set { _isInPlaylist = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsInPlaylist))); }
	}

	[Newtonsoft.Json.JsonIgnore]
	private bool _isPaused;
	[Newtonsoft.Json.JsonIgnore]
	public bool IsPaused
	{
		get => _isPaused;
		set { _isPaused = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsPaused))); }
	}

	public event PropertyChangedEventHandler? PropertyChanged;
}

public class InvertBoolConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
		=> value is bool b ? !b : true;
	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		=> value is bool b ? !b : false;
}

public class NonZeroToVisibleConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
		=> value is long l && l > 0 ? Visibility.Visible : Visibility.Collapsed;
	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		=> throw new NotImplementedException();
}

public class SliderProgressWidthConverter : IMultiValueConverter
{
	public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
	{
		if (values == null || values.Length < 3) return 0.0;
		if (values[0] is not double val || values[1] is not double max || values[2] is not double width) return 0.0;
		if (max <= 0 || width <= 0 || double.IsNaN(width)) return 0.0;
		var w = width * (val / max);
		if (w < 0) w = 0;
		if (w > width) w = width;
		return w;
	}
	public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
		=> throw new NotImplementedException();
}

public class ArtworkConverter : IValueConverter
{
	private static readonly HttpClient _http = new();
	private static readonly Dictionary<string, BitmapImage> _cache = new();
	static ArtworkConverter()
	{
		_http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
	}
	public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		var url = value as string;
		if (string.IsNullOrEmpty(url)) return null;
		if (_cache.TryGetValue(url, out var cached)) return cached;
		_ = LoadAndSetAsync(url);
		return null;
	}
	private async Task LoadAndSetAsync(string url)
	{
		try
		{
			var bytes = await _http.GetByteArrayAsync(url);
			var bmp = new BitmapImage();
			bmp.BeginInit();
			bmp.StreamSource = new MemoryStream(bytes);
			bmp.CacheOption = BitmapCacheOption.OnLoad;
			bmp.EndInit();
			bmp.Freeze();
			_cache[url] = bmp;
			BindingOperations.EnableCollectionSynchronization(_cache, _cache);
		}
		catch { }
	}
	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}

public class RelayCommand : ICommand
{
	private readonly Action _execute;
	public RelayCommand(Action execute) => _execute = execute;
	public bool CanExecute(object? parameter) => true;
	public void Execute(object? parameter) => _execute();
	public event EventHandler? CanExecuteChanged;
}
