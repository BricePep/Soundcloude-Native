using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SoundCloudClient
{
    public class TrackCache
    {
        private readonly string _cacheDir;
        private readonly long _maxSizeBytes;
        private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        public TrackCache(long maxSizeMB)
        {
            _cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicBox", "cache");
            _maxSizeBytes = maxSizeMB * 1024 * 1024;
            Directory.CreateDirectory(_cacheDir);
        }

        public void UpdateLimit(long maxSizeMB)
        {
            // Update the field — we use the new limit for eviction checks
            var newLimit = maxSizeMB * 1024 * 1024;
            var field = typeof(TrackCache).GetField("_maxSizeBytes",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field?.SetValue(this, newLimit);
        }

        /// <summary>
        /// Returns the cached file path if the track is cached, null otherwise.
        /// </summary>
        public string? GetCachedPath(string trackId)
        {
            var path = GetCachePath(trackId);
            return File.Exists(path) ? path : null;
        }

        /// <summary>
        /// Downloads the track audio and caches it. Returns the cached file path.
        /// Returns null if download fails.
        /// </summary>
        public async Task<string?> CacheTrackAsync(string trackId, string streamUrl)
        {
            try
            {
                var path = GetCachePath(trackId);
                if (File.Exists(path)) return path;

                var tmpPath = path + ".tmp";
                var bytes = await _http.GetByteArrayAsync(streamUrl);
                await File.WriteAllBytesAsync(tmpPath, bytes);
                File.Move(tmpPath, path);

                // Evict old files if over limit
                _ = Task.Run(() => EvictIfNeeded());

                return path;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Cache in the background — don't block playback.
        /// </summary>
        public void CacheInBackground(string trackId, string streamUrl)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await CacheTrackAsync(trackId, streamUrl);
                }
                catch { }
            });
        }

        /// <summary>
        /// Returns total cache size in bytes.
        /// </summary>
        public long GetCacheSize()
        {
            if (!Directory.Exists(_cacheDir)) return 0;
            return Directory.GetFiles(_cacheDir, "*.mp3")
                .Sum(f => new FileInfo(f).Length);
        }

        /// <summary>
        /// Returns the number of cached tracks.
        /// </summary>
        public int GetCachedCount()
        {
            if (!Directory.Exists(_cacheDir)) return 0;
            return Directory.GetFiles(_cacheDir, "*.mp3").Length;
        }

        /// <summary>
        /// Deletes all cached files.
        /// </summary>
        public void ClearCache()
        {
            if (!Directory.Exists(_cacheDir)) return;
            foreach (var f in Directory.GetFiles(_cacheDir, "*.mp3"))
            {
                try { File.Delete(f); } catch { }
            }
        }

        private string GetCachePath(string trackId)
        {
            return Path.Combine(_cacheDir, $"{trackId}.mp3");
        }

        private void EvictIfNeeded()
        {
            try
            {
                if (!Directory.Exists(_cacheDir)) return;
                var files = Directory.GetFiles(_cacheDir, "*.mp3")
                    .Select(f => new FileInfo(f))
                    .OrderBy(f => f.LastAccessTimeUtc)
                    .ToList();

                var totalSize = files.Sum(f => f.Length);
                while (totalSize > _maxSizeBytes && files.Count > 0)
                {
                    var oldest = files[0];
                    totalSize -= oldest.Length;
                    try { oldest.Delete(); } catch { }
                    files.RemoveAt(0);
                }
            }
            catch { }
        }
    }
}
