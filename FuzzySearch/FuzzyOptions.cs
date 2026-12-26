// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.FuzzySearch;

using System;

/// <summary>
/// Options that change how <see cref="Fuzzy.Contains(ReadOnlySpan{char}, ReadOnlySpan{char}, FuzzyOptions)"/> compares
/// a subject with a pattern.
/// </summary>
[Flags]
public enum FuzzyOptions
{
	/// <summary>The default behaviour: a letter only matches the same letter, ignoring case.</summary>
	None = 0,

	/// <summary>
	/// Ignore accents, so a plain letter in the pattern matches the accented letter in the subject and the other way
	/// round: "cafe" matches "Café", and "resume" matches "Résumé".
	/// </summary>
	/// <remarks>
	/// Both sides are decomposed (NFD) and every nonspacing mark (Unicode category Mn) is removed before matching. A
	/// letter that does not decompose into a base letter and marks, such as "ø" or "ł", is a letter of its own and
	/// still only matches itself. Like NFC normalization, this needs the runtime's globalization data.
	/// </remarks>
	IgnoreAccents = 1,
}
