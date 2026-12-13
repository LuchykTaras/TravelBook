using ImageMagick;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace TravelBook.Services
{
    public static class MediaImportService
    {
        public const long MaxImageBytes =
            50L * 1024L * 1024L;

        public const long MaxVideoBytes =
            500L * 1024L * 1024L;

        /*
         * Формати, які залишаємо БЕЗ конвертації.
         */
        private static readonly HashSet<string>
            NativeImageExtensions =
                new(StringComparer.OrdinalIgnoreCase)
                {
                    ".jpg",
                    ".jpeg",
                    ".png",
                    ".bmp",
                    ".gif",
                    ".tif",
                    ".tiff",
                    ".ico"
                };

        /*
         * Контейнери, які потенційно можуть
         * відтворюватися напряму.
         *
         * Але для MP4 ми додатково перевіримо
         * кодеки через FFprobe.
         */
        private static readonly HashSet<string>
            NativeVideoExtensions =
                new(StringComparer.OrdinalIgnoreCase)
                {
                    ".mp4",
                    ".m4v"
                };

        private static string ApplicationRoot =>
            AppDomain.CurrentDomain.BaseDirectory;


        // =====================================================
        // IMAGE IMPORT
        // =====================================================

        public static async Task<string>
            ImportImageAsync(string sourcePath)
        {
            ValidateSourceFile(
                sourcePath,
                MaxImageBytes,
                "Зображення",
                "50 MB");

            string imagesDirectory =
                Path.Combine(
                    ApplicationRoot,
                    "Images");

            Directory.CreateDirectory(
                imagesDirectory);

            string originalExtension =
                Path.GetExtension(sourcePath)
                    .ToLowerInvariant();

            /*
             * Якщо WPF нормально працює
             * з цим форматом —
             * НЕ перекодовуємо.
             */
            if (NativeImageExtensions.Contains(
                originalExtension))
            {
                string copiedFileName =
                    $"{Guid.NewGuid():N}" +
                    originalExtension;

                string destinationPath =
                    Path.Combine(
                        imagesDirectory,
                        copiedFileName);

                await CopyFileAsync(
                    sourcePath,
                    destinationPath);

                return Path.Combine(
                    "Images",
                    copiedFileName);
            }

            /*
             * WEBP / HEIC / HEIF / AVIF
             * та інші формати пробуємо
             * прочитати через Magick.NET.
             *
             * Тільки тоді конвертуємо у PNG.
             */
            string convertedFileName =
                $"{Guid.NewGuid():N}.png";

            string convertedPath =
                Path.Combine(
                    imagesDirectory,
                    convertedFileName);

            try
            {
                await Task.Run(() =>
                {
                    using var images =
                        new MagickImageCollection(
                            sourcePath);

                    if (images.Count == 0)
                    {
                        throw new InvalidOperationException(
                            "Файл не містить зображення.");
                    }

                    /*
                     * Для анімованого WEBP тощо
                     * як основне фото беремо
                     * перший кадр.
                     */
                    using var image =
                        new MagickImage(
                            images[0]);

                    image.AutoOrient();

                    image.Strip();

                    image.Format =
                        MagickFormat.Png;

                    image.Write(
                        convertedPath);
                });

                if (!File.Exists(convertedPath))
                {
                    throw new InvalidOperationException(
                        "Не вдалося створити зображення.");
                }

                return Path.Combine(
                    "Images",
                    convertedFileName);
            }
            catch
            {
                TryDeletePhysicalFile(
                    convertedPath);

                throw new InvalidOperationException(
                    "Не вдалося прочитати зображення. " +
                    "Формат не підтримується або файл пошкоджений.");
            }
        }


        // =====================================================
        // VIDEO IMPORT
        // =====================================================

        public static async Task<string>
            ImportVideoAsync(string sourcePath)
        {
            ValidateSourceFile(
                sourcePath,
                MaxVideoBytes,
                "Відео",
                "500 MB");

            string videosDirectory =
                Path.Combine(
                    ApplicationRoot,
                    "Videos");

            Directory.CreateDirectory(
                videosDirectory);

            string originalExtension =
                Path.GetExtension(sourcePath)
                    .ToLowerInvariant();

            /*
             * MP4 / M4V не перекодовуємо автоматично.
             *
             * Спочатку перевіряємо,
             * чи там H.264 + нормальний аудіокодек.
             */
            if (NativeVideoExtensions.Contains(
                    originalExtension) &&
                await IsDirectlyPlayableVideoAsync(
                    sourcePath))
            {
                string copiedFileName =
                    $"{Guid.NewGuid():N}" +
                    originalExtension;

                string destinationPath =
                    Path.Combine(
                        videosDirectory,
                        copiedFileName);

                await CopyFileAsync(
                    sourcePath,
                    destinationPath);

                return Path.Combine(
                    "Videos",
                    copiedFileName);
            }

            /*
             * Все інше приводимо до
             * MP4 + H.264 + AAC.
             */
            string convertedFileName =
                $"{Guid.NewGuid():N}.mp4";

            string convertedPath =
                Path.Combine(
                    videosDirectory,
                    convertedFileName);

            await ConvertVideoToMp4Async(
                sourcePath,
                convertedPath);

            return Path.Combine(
                "Videos",
                convertedFileName);
        }


        // =====================================================
        // VIDEO COMPATIBILITY CHECK
        // =====================================================

        private static async Task<bool>
            IsDirectlyPlayableVideoAsync(
                string sourcePath)
        {
            string ffprobe =
                GetFfprobeExecutable();

            var info =
                new ProcessStartInfo
                {
                    FileName = ffprobe,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

            info.ArgumentList.Add("-v");
            info.ArgumentList.Add("error");

            info.ArgumentList.Add(
                "-select_streams");

            info.ArgumentList.Add(
                "v:0");

            info.ArgumentList.Add(
                "-show_entries");

            info.ArgumentList.Add(
                "stream=codec_name");

            info.ArgumentList.Add(
                "-of");

            info.ArgumentList.Add(
                "default=noprint_wrappers=1:nokey=1");

            info.ArgumentList.Add(
                sourcePath);

            try
            {
                using Process? process =
                    Process.Start(info);

                if (process == null)
                {
                    return false;
                }

                string output =
                    await process
                        .StandardOutput
                        .ReadToEndAsync();

                await process
                    .WaitForExitAsync();

                if (process.ExitCode != 0)
                {
                    return false;
                }

                string videoCodec =
                    output.Trim();

                /*
                 * Найбільш безпечний варіант
                 * для MediaElement.
                 */
                return videoCodec.Equals(
                    "h264",
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                /*
                 * Якщо ffprobe не знайдений,
                 * краще виконати нормалізацію,
                 * а не ризикувати MediaElement.
                 */
                return false;
            }
        }


        // =====================================================
        // VIDEO CONVERSION
        // =====================================================

        private static async Task
            ConvertVideoToMp4Async(
                string sourcePath,
                string destinationPath)
        {
            string ffmpegPath =
                GetFfmpegExecutable();

            var info =
                new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

            info.ArgumentList.Add("-y");

            info.ArgumentList.Add("-i");
            info.ArgumentList.Add(
                sourcePath);

            /*
             * Відео.
             */
            info.ArgumentList.Add("-map");
            info.ArgumentList.Add("0:v:0");

            /*
             * Аудіо необов'язкове.
             */
            info.ArgumentList.Add("-map");
            info.ArgumentList.Add("0:a?");

            /*
             * H.264
             */
            info.ArgumentList.Add("-c:v");
            info.ArgumentList.Add("libx264");

            info.ArgumentList.Add("-preset");
            info.ArgumentList.Add("medium");

            info.ArgumentList.Add("-crf");
            info.ArgumentList.Add("23");

            info.ArgumentList.Add("-pix_fmt");
            info.ArgumentList.Add("yuv420p");

            /*
             * AAC
             */
            info.ArgumentList.Add("-c:a");
            info.ArgumentList.Add("aac");

            info.ArgumentList.Add("-b:a");
            info.ArgumentList.Add("160k");

            /*
             * MP4 швидше стартує
             * при відтворенні.
             */
            info.ArgumentList.Add("-movflags");
            info.ArgumentList.Add("+faststart");

            info.ArgumentList.Add(
                destinationPath);

            try
            {
                using Process? process =
                    Process.Start(info);

                if (process == null)
                {
                    throw new InvalidOperationException(
                        "Не вдалося запустити FFmpeg.");
                }

                Task<string> outputTask =
                    process.StandardOutput
                        .ReadToEndAsync();

                Task<string> errorTask =
                    process.StandardError
                        .ReadToEndAsync();

                await process
                    .WaitForExitAsync();

                await outputTask;

                string error =
                    await errorTask;

                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        "FFmpeg не зміг обробити відео.\n\n" +
                        error);
                }

                if (!File.Exists(destinationPath))
                {
                    throw new InvalidOperationException(
                        "MP4-файл не був створений.");
                }

                if (new FileInfo(
                        destinationPath)
                    .Length == 0)
                {
                    throw new InvalidOperationException(
                        "Створений MP4-файл порожній.");
                }
            }
            catch (Win32Exception)
            {
                TryDeletePhysicalFile(
                    destinationPath);

                throw new InvalidOperationException(
                    "FFmpeg не знайдено.\n\n" +
                    "Додай ffmpeg.exe і ffprobe.exe у:\n" +
                    @"Tools\ffmpeg\");
            }
            catch
            {
                TryDeletePhysicalFile(
                    destinationPath);

                throw;
            }
        }


        // =====================================================
        // PATH
        // =====================================================

        public static string?
            ResolveStoredPath(
                string? storedPath)
        {
            if (string.IsNullOrWhiteSpace(
                storedPath))
            {
                return null;
            }

            if (Path.IsPathRooted(
                storedPath))
            {
                return storedPath;
            }

            return Path.GetFullPath(
                Path.Combine(
                    ApplicationRoot,
                    storedPath));
        }


        public static void DeleteStoredFile(
            string? storedPath)
        {
            string? physicalPath =
                ResolveStoredPath(
                    storedPath);

            if (string.IsNullOrWhiteSpace(
                physicalPath))
            {
                return;
            }

            TryDeletePhysicalFile(
                physicalPath);
        }


        // =====================================================
        // HELPERS
        // =====================================================

        private static void ValidateSourceFile(
            string sourcePath,
            long maximumBytes,
            string fileType,
            string maximumText)
        {
            if (string.IsNullOrWhiteSpace(
                sourcePath))
            {
                throw new ArgumentException(
                    $"{fileType}: файл не вибрано.");
            }

            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException(
                    $"{fileType}: файл не знайдено.",
                    sourcePath);
            }

            var info =
                new FileInfo(
                    sourcePath);

            if (info.Length >
                maximumBytes)
            {
                throw new InvalidOperationException(
                    $"{fileType} завелике. " +
                    $"Максимальний розмір — {maximumText}.");
            }
        }


        private static async Task
            CopyFileAsync(
                string source,
                string destination)
        {
            const int bufferSize =
                1024 * 1024;

            await using FileStream sourceStream =
                new(
                    source,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize,
                    useAsync: true);

            await using FileStream destinationStream =
                new(
                    destination,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize,
                    useAsync: true);

            await sourceStream
                .CopyToAsync(
                    destinationStream);
        }


        private static string
            GetFfmpegExecutable()
        {
            string bundled =
                Path.Combine(
                    ApplicationRoot,
                    "Tools",
                    "ffmpeg",
                    "ffmpeg.exe");

            if (File.Exists(bundled))
            {
                return bundled;
            }

            return "ffmpeg";
        }


        private static string
            GetFfprobeExecutable()
        {
            string bundled =
                Path.Combine(
                    ApplicationRoot,
                    "Tools",
                    "ffmpeg",
                    "ffprobe.exe");

            if (File.Exists(bundled))
            {
                return bundled;
            }

            return "ffprobe";
        }


        private static void
            TryDeletePhysicalFile(
                string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Cleanup не повинен ламати імпорт.
            }
        }
    }
}