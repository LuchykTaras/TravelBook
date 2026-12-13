using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using TravelBook.Services;

namespace TravelBook.UI
{
    public sealed class MediaPathToUriConverter : IValueConverter
    {
        public object? Convert(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            string? storedPath =
                value as string;

            if (string.IsNullOrWhiteSpace(storedPath))
            {
                return null;
            }

            string? physicalPath =
                MediaImportService.ResolveStoredPath(
                    storedPath);

            if (string.IsNullOrWhiteSpace(physicalPath)
                || !File.Exists(physicalPath))
            {
                return null;
            }

            return new Uri(
                physicalPath,
                UriKind.Absolute);
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}