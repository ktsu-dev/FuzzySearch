// Copyright (c) 2023-2026 ktsu-dev contributors

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

[assembly: InternalsVisibleTo("ktsu.FuzzySearch.Test")]

namespace ktsu.FuzzySearch;

// Adapted from: https://gist.github.com/CDillinger/2aa02128f840bdca90340ce08ee71bc2

/// <summary>
/// Provides fuzzy string matching capabilities, allowing for approximate string matching and scoring.
/// </summary>
/// <remarks>
/// <para>
/// This implementation uses a scoring system that rewards consecutive matches, matches after separator characters,
/// and matches across camelCase boundaries, while penalizing unmatched characters.
/// </para>
/// <para>
/// Input is normalized to <see cref="NormalizationForm.FormC"/> before matching, so canonically equivalent text
/// matches whether it is precomposed (NFC) or decomposed (NFD). Normalization relies on the runtime's globalization
/// data: in an application running with invariant globalization enabled, <see cref="string.Normalize(NormalizationForm)"/>
/// is a no-op and the two forms of the same text will not match.
/// </para>
/// <para>
/// Matching advances one Unicode codepoint at a time rather than one UTF-16 code unit at a time, so a surrogate pair
/// is matched as a whole and an unpaired surrogate cannot match half of an unrelated supplementary-plane character.
/// </para>
/// </remarks>
public static class Fuzzy
{
	/// <summary>The bonus score awarded for adjacent character matches.</summary>
	internal const int adjacentMatchBonus = 5;

	/// <summary>
	/// The bonus score awarded for matches that occur after a separator character: whitespace, '_', '-', '.', '/' or
	/// '\'.
	/// </summary>
	internal const int matchAfterSeparatorBonus = 10;

	/// <summary>
	/// The bonus score awarded for matches that occur at camelCase boundaries: an uppercase letter after a lowercase
	/// letter or a digit, as in "fooBar" or "Int32Converter", or an uppercase letter that ends an uppercase run and is
	/// followed by a lowercase letter, as the "E" in "UIElement" or the "P" in "HTMLParser".
	/// </summary>
	internal const int camelCaseMatchBonus = 10;

	/// <summary>The penalty for each unmatched character at the beginning of the string.</summary>
	internal const int unmatchedPrefixLetterPenalty = -1;

	/// <summary>
	/// The maximum prefix penalty that can be applied. Once the unmatched prefix is this expensive, a longer
	/// prefix costs no more, so a match preceded by a long irrelevant prefix is deprioritized rather than
	/// punished without bound.
	/// </summary>
	internal const int maxPrefixPenalty = -5;

	/// <summary>The penalty for each unmatched character in the string.</summary>
	internal const int unmatchedLetterPenalty = -1;

	/// <summary>
	/// The maximum penalty charged for the codepoints after the whole pattern has matched. Once the trailing text is
	/// this expensive, a longer tail costs no more, so a long name that starts with the pattern is not outranked by a
	/// short one where the pattern is a poor mid-word match. Gaps between matched codepoints stay uncapped, because
	/// those measure how well the pattern matched.
	/// </summary>
	internal const int maxSuffixPenalty = -5;

	/// <summary>
	/// Determines whether the specified subject contains all characters from the pattern in sequence.
	/// </summary>
	/// <param name="subject">The span of characters to search within.</param>
	/// <param name="pattern">The sequence of characters to search for.</param>
	/// <returns>
	/// <c>true</c> if the subject contains all characters from the pattern in sequence, or the pattern is empty and the subject is not; otherwise, <c>false</c>.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Subject and pattern are normalized to <see cref="NormalizationForm.FormC"/> before comparison, so canonically
	/// equivalent text matches regardless of whether it is precomposed (NFC) or decomposed (NFD).
	/// </para>
	/// <para>
	/// Comparison advances one Unicode codepoint at a time, so a surrogate pair matches only as a whole and a lone
	/// surrogate can never match half of an unrelated supplementary-plane character.
	/// </para>
	/// </remarks>
	public static bool Contains(ReadOnlySpan<char> subject, ReadOnlySpan<char> pattern) =>
		ContainsCore(PrepareForComparison(subject), PrepareForComparison(pattern));

	/// <summary>
	/// Determines whether the specified subject contains all characters from the pattern in sequence, and calculates a match score.
	/// </summary>
	/// <param name="subject">The span of characters to search within.</param>
	/// <param name="pattern">The sequence of characters to search for.</param>
	/// <param name="outScore">
	/// When this method returns, contains the calculated match score if the pattern is found; otherwise,
	/// the score reflects how close the match was.
	/// </param>
	/// <returns>
	/// <c>true</c> if the subject contains all characters from the pattern in sequence, or the pattern is empty and the subject is not; otherwise, <c>false</c>.
	/// </returns>
	public static bool Contains(ReadOnlySpan<char> subject, ReadOnlySpan<char> pattern, out int outScore)
	{
		outScore = CalculateScore(subject, pattern, out bool wholePatternPresent);
		return wholePatternPresent;
	}

	/// <summary>
	/// Determines whether the specified subject contains all characters from the pattern in sequence, compared as
	/// <paramref name="options"/> asks.
	/// </summary>
	/// <param name="subject">The span of characters to search within.</param>
	/// <param name="pattern">The sequence of characters to search for.</param>
	/// <param name="options">
	/// How to compare. <see cref="FuzzyOptions.None"/> behaves exactly as
	/// <see cref="Contains(ReadOnlySpan{char}, ReadOnlySpan{char})"/>.
	/// </param>
	/// <returns>
	/// <c>true</c> if the subject contains all characters from the pattern in sequence, or the pattern is empty and the subject is not; otherwise, <c>false</c>.
	/// </returns>
	public static bool Contains(ReadOnlySpan<char> subject, ReadOnlySpan<char> pattern, FuzzyOptions options) =>
		ContainsCore(PrepareForComparison(subject, options), PrepareForComparison(pattern, options));

	/// <summary>
	/// Determines whether the specified subject contains all characters from the pattern in sequence, compared as
	/// <paramref name="options"/> asks, and calculates a match score.
	/// </summary>
	/// <param name="subject">The span of characters to search within.</param>
	/// <param name="pattern">The sequence of characters to search for.</param>
	/// <param name="options">
	/// How to compare. <see cref="FuzzyOptions.None"/> behaves exactly as
	/// <see cref="Contains(ReadOnlySpan{char}, ReadOnlySpan{char}, out int)"/>.
	/// </param>
	/// <param name="outScore">
	/// When this method returns, contains the calculated match score if the pattern is found; otherwise,
	/// the score reflects how close the match was. With <see cref="FuzzyOptions.IgnoreAccents"/>, the score is the
	/// one the text would get with its accents removed.
	/// </param>
	/// <returns>
	/// <c>true</c> if the subject contains all characters from the pattern in sequence, or the pattern is empty and the subject is not; otherwise, <c>false</c>.
	/// </returns>
	public static bool Contains(ReadOnlySpan<char> subject, ReadOnlySpan<char> pattern, FuzzyOptions options, out int outScore)
	{
		outScore = CalculateScoreCore(PrepareForComparison(subject, options), PrepareForComparison(pattern, options), out bool wholePatternPresent);
		return wholePatternPresent;
	}

	/// <summary>
	/// Determines whether the specified subject contains all characters from the pattern in sequence, assuming both
	/// spans are already normalized to a common form.
	/// </summary>
	/// <param name="subject">The span of characters to search within.</param>
	/// <param name="pattern">The sequence of characters to search for.</param>
	/// <returns>
	/// <c>true</c> if the subject contains all characters from the pattern in sequence, or the pattern is empty and the subject is not; otherwise, <c>false</c>.
	/// </returns>
	internal static bool ContainsCore(ReadOnlySpan<char> subject, ReadOnlySpan<char> pattern)
	{
		if (pattern.IsEmpty)
		{
			return !subject.IsEmpty;
		}

		int patternIdx = 0;
		int strIdx = 0;
		int patternLength = pattern.Length;
		int strLength = subject.Length;

		while (patternIdx != patternLength && strIdx != strLength)
		{
			int patternCharLength = CodepointLengthAt(pattern, patternIdx);
			int strCharLength = CodepointLengthAt(subject, strIdx);

			if (CodepointsEqual(pattern, patternIdx, patternCharLength, subject, strIdx, strCharLength))
			{
				patternIdx += patternCharLength;
			}

			strIdx += strCharLength;
		}

		return patternIdx == patternLength;
	}

	/// <summary>
	/// Calculates a fuzzy match score between the subject span and pattern span.
	/// </summary>
	/// <param name="subject">The span of characters to search within.</param>
	/// <param name="pattern">The sequence of characters to search for.</param>
	/// <param name="wholePatternIsPresent">
	/// When this method returns, contains <c>true</c> if the entire pattern was found in the subject,
	/// or the pattern is empty and the subject is not; otherwise, <c>false</c>.
	/// </param>
	/// <returns>A score representing the quality of the match. Higher scores indicate better matches.</returns>
	/// <remarks>
	/// <para>
	/// Subject and pattern are normalized to <see cref="NormalizationForm.FormC"/> before comparison, so canonically
	/// equivalent text matches regardless of whether it is precomposed (NFC) or decomposed (NFD).
	/// </para>
	/// <para>
	/// Scoring advances one Unicode codepoint at a time, so a surrogate pair is scored as a single character and an
	/// unpaired surrogate cannot match half of an unrelated supplementary-plane character.
	/// </para>
	/// </remarks>
	internal static int CalculateScore(ReadOnlySpan<char> subject, ReadOnlySpan<char> pattern, out bool wholePatternIsPresent) =>
		CalculateScoreCore(PrepareForComparison(subject), PrepareForComparison(pattern), out wholePatternIsPresent);

	/// <summary>
	/// Calculates a fuzzy match score between the subject span and pattern span, assuming both spans are already
	/// normalized to a common form.
	/// </summary>
	/// <param name="subject">The span of characters to search within.</param>
	/// <param name="pattern">The sequence of characters to search for.</param>
	/// <param name="wholePatternIsPresent">
	/// When this method returns, contains <c>true</c> if the entire pattern was found in the subject,
	/// or the pattern is empty and the subject is not; otherwise, <c>false</c>.
	/// </param>
	/// <returns>A score representing the quality of the match. Higher scores indicate better matches.</returns>
	internal static int CalculateScoreCore(ReadOnlySpan<char> subject, ReadOnlySpan<char> pattern, out bool wholePatternIsPresent)
	{
		if (pattern.IsEmpty)
		{
			wholePatternIsPresent = !subject.IsEmpty;
			return 0;
		}

		int score = 0;
		int patternIdx = 0;
		int patternLength = pattern.Length;
		int strIdx = 0;
		int strLength = subject.Length;

		// Counts codepoints rather than code units, so the prefix penalty reflects skipped characters and not the
		// UTF-16 width of those characters.
		int strCodepointIdx = 0;
		bool prevMatched = false;
		PreviousCodepoint prev = new() { SeparatesWords = true }; // true if first letter match gets separator bonus

		// Use "best" matched codepoint if multiple subject codepoints match the pattern
		int? bestLetterIdx = null;
		int bestLetterLength = 0;
		int bestLetterScore = 0;

		// Whether the best letter continues a run of consecutive matches. A later copy of that letter must not
		// displace it: the copy would claim the run's adjacency bonus as its own, and the boundary bonus it earns
		// would let trailing text outscore an exact match ("itemMap" over "item"). A best letter that ends no run,
		// such as the lowercase 'm' in "FileSystemManager", can still give way to a better-placed copy.
		bool bestLetterContinuesRun = false;

		// The index of the codepoint the previous iteration scored. Unmatched combining marks are skipped between
		// iterations, so this is not always the code unit before strIdx.
		int? prevScoredIdx = null;

		// The generic per-codepoint penalty below also charges the codepoints before the first match. That is
		// refunded when the first match lands, so PenalizeNonPatternCharacters stays the sole — and therefore
		// capped — source of prefix cost. Without the refund the two stack and maxPrefixPenalty bounds only one
		// of them, leaving the score falling without bound as the prefix grows.
		int prefixPenaltyCharged = 0;

		// While the best letter is still the first pattern codepoint and has not been committed, a better-placed
		// copy of it can take its place, and then everything before the copy is prefix too. These record what was
		// charged since the first match landed — the capped prefix penalty and the uncapped per-codepoint costs
		// after it — so a replacement can hand them back and charge the longer prefix through the cap instead.
		// Otherwise a stray early copy of the first letter puts the whole gap outside the cap.
		bool firstLetterProvisional = false;
		int provisionalPrefixPenalty = 0;
		int provisionalCharges = 0;

		// The per-codepoint charges made after the last match, once the whole pattern has matched. They are bounded
		// by maxSuffixPenalty when scoring ends, so a long tail is deprioritized rather than punished without bound.
		int suffixPenaltyCharged = 0;

		// A combining mark belongs to the letter before it. Unless the pattern asks for it, it is skipped rather than
		// scored, so "q\u0303Bar" costs and earns what "qBar" does.
		strIdx = SkipUnmatchedMarks(subject, strIdx, pattern, patternIdx, bestLetterIdx, bestLetterLength);

		// Loop over codepoints in subject
		while (strIdx != strLength)
		{
			bool hasPatternChar = patternIdx != patternLength;
			int scoreBeforeCodepoint = score;
			int patternCharLength = hasPatternChar ? CodepointLengthAt(pattern, patternIdx) : 0;
			int strCharLength = CodepointLengthAt(subject, strIdx);

			// Case is read from the whole codepoint, so a supplementary-plane capital such as Deseret U+10400 marks a
			// camelCase boundary like a basic-plane one.
			GetLetterCase(subject, strIdx, strCharLength, out bool strIsUpper, out bool strIsLower);

			bool nextMatch = hasPatternChar && CodepointsEqual(pattern, patternIdx, patternCharLength, subject, strIdx, strCharLength);
			bool rematch = bestLetterIdx is not null && CodepointsEqual(subject, bestLetterIdx.Value, bestLetterLength, subject, strIdx, strCharLength);

			bool advanced = nextMatch && bestLetterIdx is not null;
			bool patternRepeat = bestLetterIdx is not null && hasPatternChar && CodepointsEqual(subject, bestLetterIdx.Value, bestLetterLength, pattern, patternIdx, patternCharLength);
			if (bestLetterIdx is not null && (advanced || patternRepeat))
			{
				score += bestLetterScore;
				bestLetterIdx = null;
				bestLetterLength = 0;
				bestLetterScore = 0;
				firstLetterProvisional = false;
			}

			if (nextMatch || rematch)
			{
				int newScore = 0;

				// Whether this codepoint ends up matched. A rematch that loses to the best letter is skipped, so the
				// codepoint after it must not count as adjacent to a match or as continuing a run.
				bool matched = true;

				if (patternIdx == 0)
				{
					// First pattern codepoint matched: hand back the uncapped per-codepoint cost of the prefix,
					// so that the capped penalty applied next is all the prefix is charged.
					score -= prefixPenaltyCharged;
					prefixPenaltyCharged = 0;

					int scoreBeforePrefix = score;
					score = PenalizeNonPatternCharacters(score, patternIdx, strCodepointIdx);
					firstLetterProvisional = true;
					provisionalPrefixPenalty = score - scoreBeforePrefix;
					provisionalCharges = 0;
				}

				// A capital after a digit starts a word just as one after a lowercase letter does: the "C" of
				// "Int32Converter" or the "D" of "Vector3Distance". So does the last capital of an acronym when a
				// lowercase letter follows it: the "E" of "UIElement" or the "P" of "HTMLParser".
				bool startsWord = StartsCamelCaseWord(subject, strIdx, strCharLength, strIsUpper, prev.IsUpper, prev.EndsWord);
				newScore = ApplyBonuses(prevMatched, startsWord, prev.SeparatesWords, strIsUpper, newScore);

				// Update pattern index IF the next pattern codepoint was matched
				if (nextMatch)
				{
					patternIdx += patternCharLength;
				}

				// Update best letter in stringToSearch which may be for a "next" letter or a "rematch"
				bool displacesRun = rematch && !nextMatch && bestLetterContinuesRun;
				bool continuesRun = ContinuesRun(prevMatched, rematch, nextMatch, bestLetterIdx, prevScoredIdx);
				if (newScore >= bestLetterScore && !displacesRun)
				{
					if (ReplacesProvisionalFirstLetter(firstLetterProvisional, rematch, nextMatch))
					{
						// A copy of the first letter replaces it, so the superseded letter and everything up to
						// here is prefix: refund what was charged since the first match and charge the cap again.
						score -= provisionalPrefixPenalty + provisionalCharges;
						int scoreBeforePrefix = score;
						score = PenalizeNonPatternCharacters(score, 0, strCodepointIdx);
						provisionalPrefixPenalty = score - scoreBeforePrefix;
						provisionalCharges = 0;
					}
					else if (bestLetterIdx is not null)
					{
						// Apply penalty for now skipped letter
						score += unmatchedLetterPenalty;
						ChargeProvisional(firstLetterProvisional, ref provisionalCharges);
					}

					bestLetterIdx = strIdx;
					bestLetterLength = strCharLength;
					bestLetterScore = newScore;
					bestLetterContinuesRun = continuesRun;

					// A better-placed copy of the last letter is now the last match, so what was charged since the
					// pattern completed lies between matches, not after them, and stays uncapped.
					RestartSuffix(!hasPatternChar, score, ref suffixPenaltyCharged, ref scoreBeforeCodepoint);
				}
				else
				{
					// A rematch that loses to the current best letter is skipped too, so charge it like one.
					// Otherwise repeats of a well-scoring letter are free and can tie an exact match.
					score += unmatchedLetterPenalty;
					ChargeProvisional(firstLetterProvisional, ref provisionalCharges);
					matched = false;
				}

				prevMatched = matched;
			}
			else
			{
				score += unmatchedLetterPenalty;

				if (patternIdx == 0)
				{
					// Still before the first match, so this is prefix cost. Remember it for the refund above.
					// A subject that never matches the pattern keeps these penalties, so its score still
					// reflects how much was skipped.
					prefixPenaltyCharged += unmatchedLetterPenalty;
				}

				ChargeProvisional(firstLetterProvisional, ref provisionalCharges);
				prevMatched = false;
			}

			ChargeSuffix(!hasPatternChar, score - scoreBeforeCodepoint, ref suffixPenaltyCharged);

			UpdatePreviousCodepoint(subject, strIdx, strCharLength, strIsUpper, strIsLower, ref prev);

			prevScoredIdx = strIdx;
			strIdx = SkipUnmatchedMarks(subject, strIdx + strCharLength, pattern, patternIdx, bestLetterIdx, bestLetterLength);
			strCodepointIdx++;
		}

		// Apply score for last match
		if (bestLetterIdx is not null)
		{
			score += bestLetterScore;
		}

		// Hand back the trailing charges beyond the cap.
		score += Math.Max(suffixPenaltyCharged, maxSuffixPenalty) - suffixPenaltyCharged;

		wholePatternIsPresent = patternIdx == patternLength;
		return score;
	}

	/// <summary>
	/// Determines whether a match is a copy of the uncommitted first pattern codepoint taking that codepoint's
	/// place, rather than a match of the next pattern codepoint.
	/// </summary>
	/// <param name="firstLetterProvisional">Whether the best letter is the uncommitted first pattern codepoint.</param>
	/// <param name="rematch">Whether the subject codepoint repeats the best letter.</param>
	/// <param name="nextMatch">Whether the subject codepoint matches the next pattern codepoint.</param>
	/// <returns><c>true</c> if the match replaces the provisional first letter; otherwise, <c>false</c>.</returns>
	private static bool ReplacesProvisionalFirstLetter(bool firstLetterProvisional, bool rematch, bool nextMatch) =>
		firstLetterProvisional && rematch && !nextMatch;

	/// <summary>
	/// Determines whether a match continues a run of matched codepoints. Following the copy of the best letter that
	/// it replaces does not count: that copy is no longer matched, and counting it would let the doubled letter in
	/// "address" stop the camelCase copy in "Space" from displacing it. The copy is found by the index of the codepoint
	/// scored before this one, not by code-unit adjacency, so an unmatched combining mark between the two copies, which
	/// is skipped, does not hide it.
	/// </summary>
	/// <param name="prevMatched">Whether the previous subject codepoint matched.</param>
	/// <param name="rematch">Whether the subject codepoint repeats the best letter.</param>
	/// <param name="nextMatch">Whether the subject codepoint matches the next pattern codepoint.</param>
	/// <param name="bestLetterIdx">The index of the best letter in the subject, if there is one.</param>
	/// <param name="prevScoredIdx">The index of the subject codepoint scored before this one, if there is one.</param>
	/// <returns><c>true</c> if the match continues a run; otherwise, <c>false</c>.</returns>
	private static bool ContinuesRun(bool prevMatched, bool rematch, bool nextMatch, int? bestLetterIdx, int? prevScoredIdx)
	{
		bool followsOwnCopy = rematch && !nextMatch && bestLetterIdx is not null && bestLetterIdx == prevScoredIdx;
		return prevMatched && !followsOwnCopy;
	}

	/// <summary>
	/// Records what a codepoint was charged once the whole pattern had matched before it, so that the trailing cost
	/// can be bounded by <see cref="maxSuffixPenalty"/> when scoring ends. The bonus of a better-placed copy of the last
	/// letter is not added until scoring ends, so the charge is only per-codepoint penalties.
	/// </summary>
	/// <param name="patternComplete">Whether the whole pattern had matched before this codepoint.</param>
	/// <param name="charge">What the codepoint was charged.</param>
	/// <param name="suffixPenaltyCharged">The running total of charges after the last match.</param>
	private static void ChargeSuffix(bool patternComplete, int charge, ref int suffixPenaltyCharged)
	{
		if (patternComplete)
		{
			suffixPenaltyCharged += charge;
		}
	}

	/// <summary>
	/// Starts the trailing cost again when a copy of the last letter becomes the last match after the whole pattern
	/// has matched: what was charged before it lies between matches and stays uncapped.
	/// </summary>
	/// <param name="patternComplete">Whether the whole pattern had matched before this codepoint.</param>
	/// <param name="score">The score so far.</param>
	/// <param name="suffixPenaltyCharged">The running total of charges after the last match.</param>
	/// <param name="scoreBeforeCodepoint">The score the current codepoint's charge is measured from.</param>
	private static void RestartSuffix(bool patternComplete, int score, ref int suffixPenaltyCharged, ref int scoreBeforeCodepoint)
	{
		if (patternComplete)
		{
			suffixPenaltyCharged = 0;
			scoreBeforeCodepoint = score;
		}
	}

	/// <summary>
	/// Records a per-codepoint charge made while the first matched letter may still be replaced, so that a
	/// replacement can refund it.
	/// </summary>
	/// <param name="firstLetterProvisional">Whether the best letter is the uncommitted first pattern codepoint.</param>
	/// <param name="provisionalCharges">The running total of such charges.</param>
	private static void ChargeProvisional(bool firstLetterProvisional, ref int provisionalCharges)
	{
		if (firstLetterProvisional)
		{
			provisionalCharges += unmatchedLetterPenalty;
		}
	}

	/// <summary>
	/// Determines whether a character separates words, so that a match right after it earns
	/// <see cref="matchAfterSeparatorBonus"/>.
	/// </summary>
	/// <param name="value">The character to test.</param>
	/// <returns>
	/// <c>true</c> for whitespace and for the identifier and path separators '_', '-', '.', '/' and '\'; otherwise,
	/// <c>false</c>.
	/// </returns>
	internal static bool IsSeparator(char value) =>
		char.IsWhiteSpace(value) || value is '_' or '-' or '.' or '/' or '\\';

	/// <summary>
	/// Gets the number of UTF-16 code units occupied by the Unicode codepoint starting at the given index.
	/// </summary>
	/// <param name="value">The span to inspect.</param>
	/// <param name="index">The index of the first code unit of the codepoint.</param>
	/// <returns>
	/// <c>2</c> when the index starts a well-formed surrogate pair; otherwise <c>1</c>. An unpaired surrogate is a
	/// codepoint of its own, so it is never treated as half of a neighbouring character.
	/// </returns>
	internal static int CodepointLengthAt(ReadOnlySpan<char> value, int index) =>
		index + 1 < value.Length && char.IsHighSurrogate(value[index]) && char.IsLowSurrogate(value[index + 1])
			? 2
			: 1;

	/// <summary>
	/// Determines whether the codepoints at the given indices are the same, ignoring case.
	/// </summary>
	/// <param name="left">The span holding the first codepoint.</param>
	/// <param name="leftIndex">The index of the first code unit of the codepoint in <paramref name="left"/>.</param>
	/// <param name="leftLength">The length in code units of the codepoint in <paramref name="left"/>.</param>
	/// <param name="right">The span holding the second codepoint.</param>
	/// <param name="rightIndex">The index of the first code unit of the codepoint in <paramref name="right"/>.</param>
	/// <param name="rightLength">The length in code units of the codepoint in <paramref name="right"/>.</param>
	/// <returns><c>true</c> if the two codepoints are equal ignoring case; otherwise, <c>false</c>.</returns>
	/// <remarks>
	/// Codepoints of differing code-unit length are never equal, which is what stops an unpaired surrogate from
	/// matching one half of an unrelated surrogate pair. A supplementary-plane codepoint is compared as a whole,
	/// because <see cref="char.ToLowerInvariant(char)"/> has no case mapping for either half of a surrogate pair even
	/// when the codepoint they encode has one, such as Deseret <c>U+10400</c> and <c>U+10428</c>.
	/// </remarks>
	internal static bool CodepointsEqual(ReadOnlySpan<char> left, int leftIndex, int leftLength, ReadOnlySpan<char> right, int rightIndex, int rightLength)
	{
		if (leftLength != rightLength)
		{
			return false;
		}

		return leftLength == 2
			? SurrogatePairsEqualIgnoringCase(left.Slice(leftIndex, 2), right.Slice(rightIndex, 2))
			: CharsEqualIgnoringCase(left[leftIndex], right[rightIndex]);
	}

	/// <summary>
	/// Determines whether two supplementary-plane codepoints, each given as its surrogate pair, are the same,
	/// ignoring case.
	/// </summary>
	/// <param name="left">The surrogate pair of the first codepoint.</param>
	/// <param name="right">The surrogate pair of the second codepoint.</param>
	/// <returns><c>true</c> if the codepoints are equal ignoring case; otherwise, <c>false</c>.</returns>
	/// <remarks>
	/// Matches on either the lowercase or the uppercase forms, for the same reason as
	/// <see cref="CharsEqualIgnoringCase(char, char)"/>.
	/// </remarks>
	private static bool SurrogatePairsEqualIgnoringCase(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
	{
		if (left.SequenceEqual(right))
		{
			return true;
		}

#if NETCOREAPP3_0_OR_GREATER
		Rune leftRune = new(left[0], left[1]);
		Rune rightRune = new(right[0], right[1]);

		return Rune.ToLowerInvariant(leftRune) == Rune.ToLowerInvariant(rightRune)
			|| Rune.ToUpperInvariant(leftRune) == Rune.ToUpperInvariant(rightRune);
#else
		// Rune is not available here, but the invariant string casing maps a surrogate pair as one codepoint.
		string leftString = left.ToString();
		string rightString = right.ToString();

		return string.Equals(leftString.ToLowerInvariant(), rightString.ToLowerInvariant(), StringComparison.Ordinal)
			|| string.Equals(leftString.ToUpperInvariant(), rightString.ToUpperInvariant(), StringComparison.Ordinal);
#endif
	}

	/// <summary>
	/// Advances past the combining marks at the given index that neither the next pattern codepoint nor the best
	/// letter so far would match.
	/// </summary>
	/// <param name="subject">The text being scored.</param>
	/// <param name="index">The index of the next codepoint to score.</param>
	/// <param name="pattern">The pattern being matched.</param>
	/// <param name="patternIdx">The index of the next pattern codepoint.</param>
	/// <param name="bestLetterIdx">The index of the best letter so far, if any.</param>
	/// <param name="bestLetterLength">The length of the best letter so far, in code units.</param>
	/// <returns>The index of the next codepoint that is scored, or the length of <paramref name="subject"/>.</returns>
	private static int SkipUnmatchedMarks(ReadOnlySpan<char> subject, int index, ReadOnlySpan<char> pattern, int patternIdx, int? bestLetterIdx, int bestLetterLength)
	{
		while (index < subject.Length)
		{
			int length = CodepointLengthAt(subject, index);
			if (!IsCombiningMark(subject, index, length))
			{
				break;
			}

			bool matchesPattern = patternIdx < pattern.Length
				&& CodepointsEqual(pattern, patternIdx, CodepointLengthAt(pattern, patternIdx), subject, index, length);
			bool matchesBestLetter = bestLetterIdx is int best
				&& CodepointsEqual(subject, best, bestLetterLength, subject, index, length);
			if (matchesPattern || matchesBestLetter)
			{
				break;
			}

			index += length;
		}

		return index;
	}

	/// <summary>
	/// Records the codepoint just scored as the previous one, for the word-boundary bonuses of the next codepoint.
	/// </summary>
	/// <remarks>
	/// A combining mark belongs to the letter before it, so it leaves that letter's state in place: the "B" of
	/// "q\u0303Bar" still follows a lowercase letter, as it does in "qBar". The leading code unit is enough to tell a
	/// separator, because every separator is a basic-plane character and a surrogate never is one.
	/// </remarks>
	private static void UpdatePreviousCodepoint(ReadOnlySpan<char> subject, int index, int length, bool isUpper, bool isLower, ref PreviousCodepoint prev)
	{
		if (IsCombiningMark(subject, index, length))
		{
			return;
		}

		prev.IsUpper = isUpper;
		prev.EndsWord = isLower || IsDecimalDigit(subject, index, length);
		prev.SeparatesWords = IsSeparator(subject[index]);
	}

	/// <summary>
	/// The word-boundary state of the codepoint before the one being scored.
	/// </summary>
	private struct PreviousCodepoint
	{
		/// <summary>Whether it is an uppercase letter.</summary>
		public bool IsUpper;

		/// <summary>Whether it ends a word that an uppercase letter can follow: a lowercase letter or a digit.</summary>
		public bool EndsWord;

		/// <summary>Whether it is a separator. Before the first codepoint this is true, so a match there earns the separator bonus.</summary>
		public bool SeparatesWords;
	}

	/// <summary>
	/// Determines whether an uppercase letter at the given index would start a word at a camelCase boundary.
	/// </summary>
	/// <param name="subject">The span holding the codepoint.</param>
	/// <param name="index">The index of the first code unit of the codepoint.</param>
	/// <param name="length">The length of the codepoint in code units.</param>
	/// <param name="isUpper">Whether the codepoint is an uppercase letter.</param>
	/// <param name="prevUpper">Whether the codepoint before it is an uppercase letter.</param>
	/// <param name="prevEndsWord">Whether the codepoint before it is a lowercase letter or a digit.</param>
	/// <returns>
	/// <c>true</c> if the previous codepoint ends a word, or the codepoint ends an acronym before a lowercase letter.
	/// </returns>
	private static bool StartsCamelCaseWord(ReadOnlySpan<char> subject, int index, int length, bool isUpper, bool prevUpper, bool prevEndsWord) =>
		prevEndsWord || IsAcronymWordStart(subject, index, length, isUpper, prevUpper);

	/// <summary>
	/// Determines whether an uppercase codepoint starts a word after an acronym: it follows another uppercase letter and
	/// is followed by a lowercase one, as the "E" in "UIElement", the "D" in "XDocument" or the "P" in "HTMLParser".
	/// </summary>
	/// <param name="subject">The span holding the codepoint.</param>
	/// <param name="index">The index of the first code unit of the codepoint.</param>
	/// <param name="length">The length of the codepoint in code units.</param>
	/// <param name="isUpper">Whether the codepoint is an uppercase letter.</param>
	/// <param name="prevUpper">Whether the codepoint before it is an uppercase letter.</param>
	/// <returns><c>true</c> if the codepoint starts a word after an acronym; otherwise, <c>false</c>.</returns>
	/// <remarks>
	/// A letter inside an all-caps run, such as the "T" of "HTML", is followed by another capital or by nothing, so it
	/// starts no word. Combining marks after the codepoint belong to it, so they are skipped to find the next letter.
	/// </remarks>
	internal static bool IsAcronymWordStart(ReadOnlySpan<char> subject, int index, int length, bool isUpper, bool prevUpper)
	{
		if (!isUpper || !prevUpper)
		{
			return false;
		}

		int next = index + length;
		while (next < subject.Length)
		{
			int nextLength = CodepointLengthAt(subject, next);
			if (!IsCombiningMark(subject, next, nextLength))
			{
				GetLetterCase(subject, next, nextLength, out _, out bool nextIsLower);
				return nextIsLower;
			}

			next += nextLength;
		}

		return false;
	}

	/// <summary>
	/// Determines whether the codepoint at the given index is a combining mark (Unicode category Mn, Mc or Me).
	/// </summary>
	/// <param name="value">The span holding the codepoint.</param>
	/// <param name="index">The index of the first code unit of the codepoint.</param>
	/// <param name="length">The length of the codepoint in code units.</param>
	/// <returns><c>true</c> if the codepoint is a combining mark; otherwise, <c>false</c>.</returns>
	/// <remarks>
	/// No codepoint below U+0300 is a combining mark, so those return at once. A surrogate pair is classified without
	/// allocating where <c>System.Text.Rune</c> is available, because this runs for every codepoint of every subject.
	/// </remarks>
	internal static bool IsCombiningMark(ReadOnlySpan<char> value, int index, int length)
	{
		if (length == 1 && value[index] < '\u0300')
		{
			return false;
		}

		System.Globalization.UnicodeCategory category = length == 2
#if NETCOREAPP3_0_OR_GREATER
			? Rune.GetUnicodeCategory(new Rune(value[index], value[index + 1]))
#else
			? System.Globalization.CharUnicodeInfo.GetUnicodeCategory(value.Slice(index, 2).ToString(), 0)
#endif
			: System.Globalization.CharUnicodeInfo.GetUnicodeCategory(value[index]);

		return category is System.Globalization.UnicodeCategory.NonSpacingMark
			or System.Globalization.UnicodeCategory.SpacingCombiningMark
			or System.Globalization.UnicodeCategory.EnclosingMark;
	}

	/// <summary>
	/// Determines whether the codepoint at the given index is a decimal digit (Unicode category Nd).
	/// </summary>
	/// <param name="value">The span holding the codepoint.</param>
	/// <param name="index">The index of the first code unit of the codepoint.</param>
	/// <param name="length">The length of the codepoint in code units.</param>
	/// <returns><c>true</c> if the codepoint is a decimal digit; otherwise, <c>false</c>.</returns>
	/// <remarks>
	/// A supplementary-plane digit such as U+1D7D1 MATHEMATICAL BOLD DIGIT THREE is classified as a whole, because
	/// <see cref="char.IsDigit(char)"/> sees only a surrogate in either half of the pair.
	/// </remarks>
	internal static bool IsDecimalDigit(ReadOnlySpan<char> value, int index, int length)
	{
		if (length == 2)
		{
#if NETCOREAPP3_0_OR_GREATER
			return Rune.IsDigit(new Rune(value[index], value[index + 1]));
#else
			return System.Globalization.CharUnicodeInfo.GetUnicodeCategory(value.Slice(index, 2).ToString(), 0) == System.Globalization.UnicodeCategory.DecimalDigitNumber;
#endif
		}

		return char.IsDigit(value[index]);
	}

	/// <summary>
	/// Determines whether the codepoint at the given index is an uppercase or a lowercase letter.
	/// </summary>
	/// <param name="value">The span holding the codepoint.</param>
	/// <param name="index">The index of the first code unit of the codepoint.</param>
	/// <param name="length">The length of the codepoint in code units.</param>
	/// <param name="isUpper">When this method returns, whether the codepoint is an uppercase letter.</param>
	/// <param name="isLower">When this method returns, whether the codepoint is a lowercase letter.</param>
	/// <remarks>
	/// A codepoint is uppercase when its Unicode category is <see cref="UnicodeCategory.UppercaseLetter"/> or
	/// <see cref="UnicodeCategory.TitlecaseLetter"/>, and lowercase when it is
	/// <see cref="UnicodeCategory.LowercaseLetter"/>. The category catches letters whose other case is missing or
	/// takes more than one character, such as <c>ß</c>, <c>ı</c>, <c>ᴀ</c> and <c>ℝ</c>, which a case round-trip
	/// alone calls caseless. A codepoint whose lowercase and uppercase forms differ is also classified by which form
	/// it equals, so cased symbols such as <c>Ⓐ</c> and <c>Ⅰ</c> keep their case. Caseless characters are neither.
	/// A titlecase digraph such as <c>ǅ</c> counts as uppercase, because it starts a word.
	/// A supplementary-plane codepoint is cased as a whole, because <see cref="char.ToLowerInvariant(char)"/>
	/// has no case mapping for either half of a surrogate pair.
	/// </remarks>
	internal static void GetLetterCase(ReadOnlySpan<char> value, int index, int length, out bool isUpper, out bool isLower)
	{
		if (length == 2)
		{
#if NETCOREAPP3_0_OR_GREATER
			Rune rune = new(value[index], value[index + 1]);
			Rune runeLower = Rune.ToLowerInvariant(rune);
			Rune runeUpper = Rune.ToUpperInvariant(rune);
			bool runeIsCased = runeLower != runeUpper;
			UnicodeCategory runeCategory = Rune.GetUnicodeCategory(rune);

			isUpper = IsUpperCategory(runeCategory) || (runeIsCased && rune == runeUpper);
			isLower = runeCategory == UnicodeCategory.LowercaseLetter || (runeIsCased && rune == runeLower);
#else
			// Rune is not available here, but the invariant string casing maps a surrogate pair as one codepoint.
			string pair = value.Slice(index, 2).ToString();
			string pairLower = pair.ToLowerInvariant();
			string pairUpper = pair.ToUpperInvariant();
			bool pairIsCased = !string.Equals(pairLower, pairUpper, StringComparison.Ordinal);
			UnicodeCategory pairCategory = CharUnicodeInfo.GetUnicodeCategory(pair, 0);

			isUpper = IsUpperCategory(pairCategory) || (pairIsCased && string.Equals(pair, pairUpper, StringComparison.Ordinal));
			isLower = pairCategory == UnicodeCategory.LowercaseLetter || (pairIsCased && string.Equals(pair, pairLower, StringComparison.Ordinal));
#endif
			return;
		}

		char c = value[index];
		char lower = char.ToLowerInvariant(c);
		char upper = char.ToUpperInvariant(c);
		bool isCased = lower != upper;
		UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);

		isUpper = IsUpperCategory(category) || (isCased && c == upper);
		isLower = category == UnicodeCategory.LowercaseLetter || (isCased && c == lower);
	}

	/// <summary>
	/// Determines whether a Unicode category starts a word the way a capital does.
	/// </summary>
	/// <param name="category">The category to test.</param>
	/// <returns>
	/// <c>true</c> for <see cref="UnicodeCategory.UppercaseLetter"/> and <see cref="UnicodeCategory.TitlecaseLetter"/>;
	/// otherwise, <c>false</c>.
	/// </returns>
	private static bool IsUpperCategory(UnicodeCategory category) =>
		category is UnicodeCategory.UppercaseLetter or UnicodeCategory.TitlecaseLetter;

	/// <summary>
	/// Determines whether two characters are the same, ignoring case.
	/// </summary>
	/// <param name="left">The first character.</param>
	/// <param name="right">The second character.</param>
	/// <returns><c>true</c> if the characters are equal ignoring case; otherwise, <c>false</c>.</returns>
	/// <remarks>
	/// Comparing lowercase forms alone is not enough, because some letters have more than one lowercase form that
	/// share an uppercase one. The Greek final sigma <c>ς</c> and <c>σ</c> both uppercase to <c>Σ</c>, but only
	/// <c>σ</c> is what <c>Σ</c> lowercases to; likewise the micro sign <c>µ</c> uppercases to <c>Μ</c>, which
	/// lowercases to <c>μ</c>. Matching on either the lowercase or the uppercase forms makes both pairs equal.
	/// <para>
	/// The Turkish dotted capital <c>İ</c> (U+0130) and dotless small <c>ı</c> (U+0131) have no invariant case
	/// mapping at all, so neither form pairs them with <c>i</c> or <c>I</c>. Both are folded to <c>i</c> first, which
	/// makes <c>İ</c>, <c>i</c>, <c>I</c> and <c>ı</c> all equal.
	/// </para>
	/// </remarks>
	private static bool CharsEqualIgnoringCase(char left, char right)
	{
		if (left == right)
		{
			return true;
		}

		left = FoldCaseOutliers(left);
		right = FoldCaseOutliers(right);

		return left == right
			|| char.ToLowerInvariant(left) == char.ToLowerInvariant(right)
			|| char.ToUpperInvariant(left) == char.ToUpperInvariant(right);
	}

	/// <summary>
	/// Folds the letters that the invariant case mappings fail to pair with their other case, and leaves every other
	/// character unchanged.
	/// </summary>
	/// <param name="c">The character to fold.</param>
	/// <returns>The folded character.</returns>
	/// <remarks>
	/// The Turkish dotted capital <c>İ</c> and dotless small <c>ı</c> fold to <c>i</c>. The Greek theta symbol
	/// <c>ϑ</c> uppercases to <c>Θ</c> and the capital theta symbol <c>ϴ</c> lowercases to <c>θ</c>, so each pairs
	/// with <c>θ</c> but not with the other; both fold to <c>θ</c>.
	/// </remarks>
	private static char FoldCaseOutliers(char c) => c switch
	{
		'\u0130' or '\u0131' => 'i',
		'\u03D1' or '\u03F4' => '\u03B8',
		_ => c,
	};

	/// <summary>
	/// Normalizes a span for comparison: <see cref="NormalizeForComparison(ReadOnlySpan{char})"/>, then
	/// <see cref="SplitCaselessComposites(ReadOnlySpan{char})"/>.
	/// </summary>
	/// <param name="value">The span to prepare.</param>
	/// <returns>The prepared text.</returns>
	internal static ReadOnlySpan<char> PrepareForComparison(ReadOnlySpan<char> value) =>
		SplitCaselessComposites(NormalizeForComparison(value));

	/// <summary>
	/// Prepares a span for comparison as <paramref name="options"/> asks: accents are removed first when
	/// <see cref="FuzzyOptions.IgnoreAccents"/> is set, then the text goes through
	/// <see cref="PrepareForComparison(ReadOnlySpan{char})"/>.
	/// </summary>
	/// <param name="value">The span to prepare.</param>
	/// <param name="options">The comparison options.</param>
	/// <returns>The prepared text.</returns>
	internal static ReadOnlySpan<char> PrepareForComparison(ReadOnlySpan<char> value, FuzzyOptions options) =>
		(options & FuzzyOptions.IgnoreAccents) != 0
			? PrepareForComparison(RemoveAccents(value))
			: PrepareForComparison(value);

	/// <summary>
	/// Removes accents: decomposes the text to <see cref="NormalizationForm.FormD"/> and drops every nonspacing mark.
	/// </summary>
	/// <param name="value">The span to fold.</param>
	/// <returns><paramref name="value"/> itself when it is ASCII; otherwise the folded text.</returns>
	/// <remarks>
	/// Unpaired surrogates and U+FFFE are kept where they are and the well-formed text around them is still folded, as
	/// <see cref="NormalizeForComparison(ReadOnlySpan{char})"/> does for NFC.
	/// </remarks>
	internal static ReadOnlySpan<char> RemoveAccents(ReadOnlySpan<char> value)
	{
		if (IsAscii(value))
		{
			return value;
		}

		ReadOnlySpan<char> decomposed = NormalizeWellFormedRuns(value, NormalizationForm.FormD);
		StringBuilder builder = new(decomposed.Length);
		int i = 0;
		while (i < decomposed.Length)
		{
			int length = CodepointLengthAt(decomposed, i);
			if (!IsNonSpacingMark(decomposed, i, length))
			{
				for (int j = 0; j < length; j++)
				{
					builder.Append(decomposed[i + j]);
				}
			}

			i += length;
		}

		return builder.ToString().AsSpan();
	}

	/// <summary>
	/// Determines whether the codepoint at the given index is a nonspacing mark (Unicode category Mn), such as a
	/// combining acute accent.
	/// </summary>
	/// <param name="value">The span holding the codepoint.</param>
	/// <param name="index">The index of the first code unit of the codepoint.</param>
	/// <param name="length">The length of the codepoint in code units.</param>
	/// <returns><c>true</c> if the codepoint is a nonspacing mark; otherwise, <c>false</c>.</returns>
	internal static bool IsNonSpacingMark(ReadOnlySpan<char> value, int index, int length)
	{
		if (length == 1 && value[index] < '\u0300')
		{
			return false;
		}

		UnicodeCategory category = length == 2
			? CharUnicodeInfo.GetUnicodeCategory(value.Slice(index, 2).ToString(), 0)
			: CharUnicodeInfo.GetUnicodeCategory(value[index]);

		return category == UnicodeCategory.NonSpacingMark;
	}

	/// <summary>
	/// Splits each precomposed letter whose other case has no precomposed form into a cased letter and the
	/// combining marks that follow it, so that it can match its other case.
	/// </summary>
	/// <param name="value">Text already normalized to <see cref="NormalizationForm.FormC"/>.</param>
	/// <returns><paramref name="value"/> itself when it holds no such letter; otherwise the split text.</returns>
	/// <remarks>
	/// <c>ǰ</c> uppercases to <c>J</c> followed by a combining caron, which stays two codepoints in
	/// <see cref="NormalizationForm.FormC"/>, so comparing one codepoint at a time can never pair it with <c>ǰ</c>.
	/// Splitting <c>ǰ</c> into <c>j</c> and the caron lines both up. Each letter is split only as far as needed to
	/// reach a letter that has a case partner: <c>ΐ</c> becomes <c>ϊ</c> and an acute, which matches
	/// <c>Ϊ</c> followed by an acute.
	/// </remarks>
	internal static ReadOnlySpan<char> SplitCaselessComposites(ReadOnlySpan<char> value)
	{
		bool hasSplit = false;
		foreach (char c in value)
		{
			if (CaselessCompositeSplit(c) is not null)
			{
				hasSplit = true;
				break;
			}
		}

		if (!hasSplit)
		{
			return value;
		}

		StringBuilder builder = new(value.Length + 8);
		for (int i = 0; i < value.Length; i++)
		{
			string? split = CaselessCompositeSplit(value[i]);
			if (split is null)
			{
				builder.Append(value[i]);
			}
			else
			{
				builder.Append(split);
			}
		}

		return builder.ToString().AsSpan();
	}

	/// <summary>
	/// Gets the split form of a precomposed letter whose other case has no precomposed form.
	/// </summary>
	/// <param name="c">The character to look up.</param>
	/// <returns>The letter's split form, or <see langword="null"/> when it needs no split.</returns>
	/// <remarks>
	/// These are every Basic Multilingual Plane letter that is its own NFC form, decomposes, and has no simple
	/// invariant case mapping, apart from <c>İ</c> (folded separately) and <c>ϓ</c> and <c>ϔ</c> (whose base letter
	/// is caseless too). A test checks the table against that rule.
	/// </remarks>
	internal static string? CaselessCompositeSplit(char c) => c switch
	{
		'\u01F0' => "\u006A\u030C", // ǰ
		'\u0390' => "\u03CA\u0301", // ΐ
		'\u03B0' => "\u03CB\u0301", // ΰ
		'\u1E96' => "\u0068\u0331", // ẖ
		'\u1E97' => "\u0074\u0308", // ẗ
		'\u1E98' => "\u0077\u030A", // ẘ
		'\u1E99' => "\u0079\u030A", // ẙ
		'\u1F50' => "\u03C5\u0313", // ὐ
		'\u1F52' => "\u03C5\u0313\u0300", // ὒ
		'\u1F54' => "\u03C5\u0313\u0301", // ὔ
		'\u1F56' => "\u03C5\u0313\u0342", // ὖ
		'\u1FB2' => "\u1F70\u0345", // ᾲ
		'\u1FB4' => "\u03AC\u0345", // ᾴ
		'\u1FB6' => "\u03B1\u0342", // ᾶ
		'\u1FB7' => "\u03B1\u0342\u0345", // ᾷ
		'\u1FC2' => "\u1F74\u0345", // ῂ
		'\u1FC4' => "\u03AE\u0345", // ῄ
		'\u1FC6' => "\u03B7\u0342", // ῆ
		'\u1FC7' => "\u03B7\u0342\u0345", // ῇ
		'\u1FD2' => "\u03CA\u0300", // ῒ
		'\u1FD6' => "\u03B9\u0342", // ῖ
		'\u1FD7' => "\u03CA\u0342", // ῗ
		'\u1FE2' => "\u03CB\u0300", // ῢ
		'\u1FE4' => "\u03C1\u0313", // ῤ
		'\u1FE6' => "\u03C5\u0342", // ῦ
		'\u1FE7' => "\u03CB\u0342", // ῧ
		'\u1FF2' => "\u1F7C\u0345", // ῲ
		'\u1FF4' => "\u03CE\u0345", // ῴ
		'\u1FF6' => "\u03C9\u0342", // ῶ
		'\u1FF7' => "\u03C9\u0342\u0345", // ῷ
		_ => null,
	};

	/// <summary>
	/// Normalizes a span to <see cref="NormalizationForm.FormC"/> so that canonically equivalent text compares equal.
	/// </summary>
	/// <param name="value">The span to normalize.</param>
	/// <returns>
	/// The normalized text, or <paramref name="value"/> itself when it is already in that form or cannot be normalized.
	/// </returns>
	/// <remarks>
	/// ASCII-only text is always already in <see cref="NormalizationForm.FormC"/>, so the common case is served by a
	/// scan that allocates nothing. Only text containing a non-ASCII character pays for the conversion.
	/// </remarks>
	internal static ReadOnlySpan<char> NormalizeForComparison(ReadOnlySpan<char> value)
	{
		if (IsAscii(value))
		{
			return value;
		}

		// Text that is not well-formed Unicode (for example a lone surrogate, or U+FFFE) cannot be normalized
		// as a whole. Normalize the well-formed text around it instead, so one stray surrogate does not
		// switch off canonical equivalence for the rest of the string. Checking first, rather than letting
		// Normalize throw, keeps such text from raising and catching an exception on every call.
		if (HasUnnormalizableCodeUnit(value))
		{
			return NormalizeWellFormedRuns(value);
		}

		return TryNormalize(value.ToString(), out string normalized)
			? normalized.AsSpan()
			: NormalizeWellFormedRuns(value);
	}

	/// <summary>
	/// Determines whether <paramref name="value"/> holds a code unit that makes <see cref="string.Normalize(NormalizationForm)"/>
	/// throw: an unpaired surrogate, or U+FFFE.
	/// </summary>
	/// <param name="value">The span to inspect.</param>
	/// <returns><see langword="true"/> if the span holds such a code unit; otherwise <see langword="false"/>.</returns>
	internal static bool HasUnnormalizableCodeUnit(ReadOnlySpan<char> value)
	{
		int i = 0;
		while (i < value.Length)
		{
			char c = value[i];
			if (c == '\uFFFE')
			{
				return true;
			}

			if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
			{
				i += 2;
			}
			else if (char.IsSurrogate(c))
			{
				return true;
			}
			else
			{
				i++;
			}
		}

		return false;
	}

	/// <summary>
	/// Normalizes <paramref name="text"/> to <see cref="NormalizationForm.FormC"/>, or reports that it cannot be.
	/// </summary>
	/// <param name="text">The text to normalize.</param>
	/// <param name="normalized">The normalized text, or <paramref name="text"/> itself when it cannot be normalized.</param>
	/// <returns><see langword="true"/> if the text was normalized; otherwise <see langword="false"/>.</returns>
	private static bool TryNormalize(string text, out string normalized) =>
		TryNormalize(text, NormalizationForm.FormC, out normalized);

	/// <summary>
	/// Normalizes <paramref name="text"/> to <paramref name="form"/>, or reports that it cannot be.
	/// </summary>
	/// <param name="text">The text to normalize.</param>
	/// <param name="form">The normalization form to convert to.</param>
	/// <param name="normalized">The normalized text, or <paramref name="text"/> itself when it cannot be normalized.</param>
	/// <returns><see langword="true"/> if the text was normalized; otherwise <see langword="false"/>.</returns>
	private static bool TryNormalize(string text, NormalizationForm form, out string normalized)
	{
		try
		{
			normalized = text.Normalize(form);
			return true;
		}
		catch (ArgumentException)
		{
			normalized = text;
			return false;
		}
	}

	/// <summary>
	/// Normalizes each well-formed run of <paramref name="value"/> to <see cref="NormalizationForm.FormC"/>, leaving
	/// every unpaired surrogate and every U+FFFE where it was.
	/// </summary>
	/// <param name="value">Text that could not be normalized as a whole.</param>
	/// <returns>The text with its well-formed runs normalized.</returns>
	/// <remarks>
	/// An unpaired surrogate has no canonical composition with its neighbours, so treating it as a run boundary gives
	/// the same result as normalizing the valid text on either side of it. U+FFFE, which a byte-swapped BOM decodes
	/// to, is the one other code point normalization rejects, and is treated the same way. A run that still cannot be
	/// normalized is kept as given, so the method never throws.
	/// </remarks>
	private static ReadOnlySpan<char> NormalizeWellFormedRuns(ReadOnlySpan<char> value) =>
		NormalizeWellFormedRuns(value, NormalizationForm.FormC);

	/// <summary>
	/// Normalizes each well-formed run of <paramref name="value"/> to <paramref name="form"/>, leaving every unpaired
	/// surrogate and every U+FFFE where it was.
	/// </summary>
	/// <param name="value">The text to normalize.</param>
	/// <param name="form">The normalization form to convert to.</param>
	/// <returns>The text with its well-formed runs normalized.</returns>
	private static ReadOnlySpan<char> NormalizeWellFormedRuns(ReadOnlySpan<char> value, NormalizationForm form)
	{
		StringBuilder builder = new(value.Length);
		int runStart = 0;

		for (int i = 0; i < value.Length; i++)
		{
			char c = value[i];
			if (!char.IsSurrogate(c) && c != '\uFFFE')
			{
				continue;
			}

			if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
			{
				i++;
				continue;
			}

			AppendNormalized(builder, value[runStart..i], form);
			builder.Append(c);
			runStart = i + 1;
		}

		AppendNormalized(builder, value[runStart..], form);
		return builder.ToString().AsSpan();

		static void AppendNormalized(StringBuilder builder, ReadOnlySpan<char> run, NormalizationForm form)
		{
			if (run.IsEmpty)
			{
				return;
			}

			TryNormalize(run.ToString(), form, out string normalized);
			builder.Append(normalized);
		}
	}

	/// <summary>
	/// Determines whether every character in the span is an ASCII character.
	/// </summary>
	/// <param name="value">The span to inspect.</param>
	/// <returns><c>true</c> if the span contains only ASCII characters; otherwise, <c>false</c>.</returns>
	internal static bool IsAscii(ReadOnlySpan<char> value)
	{
		foreach (char c in value)
		{
			if (c > 0x7F)
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Applies bonus scores for various match characteristics.
	/// </summary>
	/// <param name="prevMatched">Whether the previous character was a match.</param>
	/// <param name="prevLower">
	/// Whether an uppercase letter here starts a word at a camelCase boundary: the previous character is a lowercase
	/// letter or a digit, or the letter ends an acronym and a lowercase letter follows it.
	/// </param>
	/// <param name="prevSeparator">Whether the previous character was a separator.</param>
	/// <param name="isUpper">Whether the current codepoint is an uppercase letter.</param>
	/// <param name="newScore">The current score to apply bonuses to.</param>
	/// <returns>The updated score after applying any applicable bonuses.</returns>
	internal static int ApplyBonuses(bool prevMatched, bool prevLower, bool prevSeparator, bool isUpper, int newScore)
	{
		// Apply bonus for consecutive bonuses
		if (prevMatched)
		{
			newScore += adjacentMatchBonus;
		}

		// Apply bonus for matches after a separator
		if (prevSeparator)
		{
			newScore += matchAfterSeparatorBonus;
		}

		// Apply bonus across camel case boundaries
		if (prevLower && isUpper)
		{
			newScore += camelCaseMatchBonus;
		}

		return newScore;
	}

	/// <summary>
	/// Applies penalties for characters that don't match the pattern.
	/// </summary>
	/// <param name="score">The current score to apply penalties to.</param>
	/// <param name="patternIdx">The current index in the pattern.</param>
	/// <param name="precedingCodepointCount">
	/// The number of subject codepoints preceding the match. This is a count of characters, not of UTF-16 code units,
	/// so a supplementary-plane prefix is penalized the same as a basic-plane prefix of the same length.
	/// </param>
	/// <returns>The updated score after applying any applicable penalties.</returns>
	internal static int PenalizeNonPatternCharacters(int score, int patternIdx, int precedingCodepointCount)
	{
		// Apply penalty for each letter before the first pattern match
		// Note: Math.Max because penalties are negative values. So max is smallest penalty.
		if (patternIdx == 0)
		{
			int penalty = Math.Max(precedingCodepointCount * unmatchedPrefixLetterPenalty, maxPrefixPenalty);
			score += penalty;
		}

		return score;
	}
}
