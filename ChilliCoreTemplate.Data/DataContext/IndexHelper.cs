using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Data
{
    public static class IndexHelper
    {
        public static decimal IndexForAlphaNumericSorting(string s)
        {
            var result = Decimal.MinValue;
            if (String.IsNullOrEmpty(s)) return result;

            var values = " '0123456789ABCDEFGHIJKLMONPQRSTUVWXYZ";

            var padded = s.ToUpper().PadRight(16).Take(16).Reverse().ToArray();

            for (var i = 0; i < 16; i++)
            {
                var index = Math.Max(values.IndexOf(padded[i]), 0);
                result += index * (decimal)Math.Pow(38, i);
            }
            return result;
        }

        public static Tuple<decimal, decimal> StartsWith(string s)
        {
            return new Tuple<decimal, decimal>(IndexForAlphaNumericSorting(s), IndexForAlphaNumericSorting(s + "Z"));
        }

        /// <summary>
        /// A sort index for each word of a multi-word string, so a search can match on any word, not only the first.
        /// Runs of single characters (initials such as "J R") are joined into one word; a lone single character is dropped.
        /// Returns an empty list when there is only one word, as the full-string index already covers it.
        /// </summary>
        public static List<decimal> WordIndexesForAlphaNumericSorting(string s)
        {
            var words = GetWordsFromSearchString(s);

            return words.Select(IndexForAlphaNumericSorting).ToList();
        }

        private static List<string> GetWordsFromSearchString(string s)
        {
            var result = new List<string>();
            if (String.IsNullOrEmpty(s)) return result;

            var singleCharacterWord = String.Empty;
            foreach (var word in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (word.Length > 1)
                {
                    if (singleCharacterWord.Length > 1) result.Add(singleCharacterWord);
                    singleCharacterWord = String.Empty;
                    result.Add(word);
                    continue;
                }
                singleCharacterWord += word;
            }
            if (singleCharacterWord.Length > 1) result.Add(singleCharacterWord);

            return result.Count > 1 ? result : [];
        }
    }
}
