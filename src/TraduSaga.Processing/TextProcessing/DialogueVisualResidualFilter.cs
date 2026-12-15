using System;
using System.Linq;
using System.Runtime.InteropServices;
using OpenCvSharp;

namespace TraduSaga.Processing.TextProcessing
{
    internal sealed class DialogueVisualResidualFilter
    {
        private readonly object _sync = new();
        private PublishedDialogue _publishedDialogue;
        private long _latestPublishedOrder;

        public bool IsSameVisibleDialogueResidual(TextDetectionResult candidate)
        {
            lock (_sync)
            {
                if (_publishedDialogue == null
                    || string.IsNullOrWhiteSpace(candidate?.ValidatedText)
                    || (!string.IsNullOrWhiteSpace(candidate.SpeakerText)
                        && !string.IsNullOrWhiteSpace(_publishedDialogue.SpeakerText)
                        && !string.Equals(candidate.SpeakerText.Trim(), _publishedDialogue.SpeakerText,
                            StringComparison.OrdinalIgnoreCase))
                    || (!IsStrictPrefix(candidate.ValidatedText, _publishedDialogue.SourceText)
                        && !IsStrictPrefix(candidate.ValidatedText, _publishedDialogue.Translation)
                        && !IsStrictPrefix(candidate.ValidatedText, _publishedDialogue.DisplayText)))
                {
                    return false;
                }

                var currentPixels = ReadRegion(candidate.SourceImage, _publishedDialogue.Bounds);
                return currentPixels != null
                    && currentPixels.Length == _publishedDialogue.Pixels.Length
                    && currentPixels.SequenceEqual(_publishedDialogue.Pixels);
            }
        }

        public void RecordPublished(TextDetectionResult source, string translation, long order)
        {
            PublishedDialogue latest = null;
            if (source != null
                && !string.IsNullOrWhiteSpace(source.ValidatedText)
                && !string.IsNullOrWhiteSpace(translation))
            {
                var bounds = SpeakerAreaTextFilter.GetDialogueBounds(
                    source.SourceLines ?? Array.Empty<TraduSaga.OCR.OcrTextLine>(), source.CaptureArea, source.SpeakerArea);
                var pixels = ReadRegion(source.SourceImage, bounds);
                if (pixels != null)
                {
                    latest = new PublishedDialogue(
                        source.ValidatedText,
                        translation,
                        source.SpeakerText?.Trim(),
                        string.IsNullOrWhiteSpace(source.SpeakerText)
                            ? translation
                            : source.SpeakerText.Trim() + Environment.NewLine + translation,
                        bounds,
                        pixels,
                        order);
                }
            }

            lock (_sync)
            {
                if (order > _latestPublishedOrder)
                {
                    _latestPublishedOrder = order;
                    _publishedDialogue = latest;
                }
            }
        }

        private static bool IsStrictPrefix(string candidate, string translation)
        {
            candidate = Normalize(candidate);
            translation = Normalize(translation);
            var candidateLength = GetComparisonLength(candidate);
            var translationLength = GetComparisonLength(translation);
            return candidateLength > 0
                && candidateLength < translationLength
                && string.Compare(candidate, 0, translation, 0, candidateLength,
                    StringComparison.OrdinalIgnoreCase) == 0;
        }

        private static string Normalize(string value)
            => string.Join(' ', value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        private static int GetComparisonLength(string value)
        {
            var end = value.Length;
            while (end > 0 && (char.IsWhiteSpace(value[end - 1]) || char.IsPunctuation(value[end - 1])))
            {
                end--;
            }

            return end;
        }

        private static byte[] ReadRegion(byte[] imageBytes, System.Drawing.RectangleF bounds)
        {
            if (imageBytes == null || imageBytes.Length == 0 || bounds.IsEmpty)
            {
                return null;
            }

            try
            {
                using var image = Cv2.ImDecode(imageBytes, ImreadModes.Color);
                if (image.Empty())
                {
                    return null;
                }

                if (!float.IsFinite(bounds.Left)
                    || !float.IsFinite(bounds.Top)
                    || !float.IsFinite(bounds.Right)
                    || !float.IsFinite(bounds.Bottom)
                    || bounds.Left < 0
                    || bounds.Top < 0
                    || bounds.Right > image.Cols
                    || bounds.Bottom > image.Rows)
                {
                    return null;
                }

                var left = (int)Math.Floor(bounds.Left);
                var top = (int)Math.Floor(bounds.Top);
                var right = (int)Math.Ceiling(bounds.Right);
                var bottom = (int)Math.Ceiling(bounds.Bottom);
                if (right <= left || bottom <= top)
                {
                    return null;
                }

                using var region = new Mat(image, new Rect(left, top, right - left, bottom - top));
                using var continuousRegion = region.Clone();
                var pixels = new byte[checked((int)(continuousRegion.Total() * continuousRegion.ElemSize()))];
                Marshal.Copy(continuousRegion.Data, pixels, 0, pixels.Length);
                return pixels;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private sealed record PublishedDialogue(
            string SourceText,
            string Translation,
            string SpeakerText,
            string DisplayText,
            System.Drawing.RectangleF Bounds,
            byte[] Pixels,
            long Order);
    }
}
