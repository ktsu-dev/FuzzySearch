// Copyright (c) 2023-2026 ktsu-dev contributors

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace ktsu.FuzzySearch.Tests;

[TestClass]
public class FuzzyTests
{
	#region Contains Tests

	[TestMethod]
	public void Contains_ExactMatch_ReturnsTrue()
	{
		// Arrange
		string subject = "hello";
		string pattern = "hello";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsTrue(result, "Exact match should return true.");
	}

	[TestMethod]
	public void Contains_SubsequenceMatch_ReturnsTrue()
	{
		// Arrange
		string subject = "hello world";
		string pattern = "hlowrd";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsTrue(result, "Subsequence match should return true.");
	}

	[TestMethod]
	public void Contains_CaseDifferenceMatch_ReturnsTrue()
	{
		// Arrange
		string subject = "Hello World";
		string pattern = "helloworld";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsTrue(result, "Case-insensitive match should return true.");
	}

	[TestMethod]
	public void Contains_NoMatch_ReturnsFalse()
	{
		// Arrange
		string subject = "hello";
		string pattern = "world";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsFalse(result, "Non-matching pattern should return false.");
	}

	[TestMethod]
	public void Contains_PatternLongerThanSubject_ReturnsFalse()
	{
		// Arrange
		string subject = "hi";
		string pattern = "hello";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsFalse(result, "Pattern longer than subject should return false.");
	}

	[TestMethod]
	public void Contains_EmptyPattern_ReturnsTrue()
	{
		// Arrange
		string subject = "hello";
		string pattern = "";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsTrue(result, "Empty pattern should match any non-empty subject.");
	}

	[TestMethod]
	public void Contains_EmptySubject_ReturnsFalse()
	{
		// Arrange
		string subject = "";
		string pattern = "hello";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsFalse(result, "Empty subject with non-empty pattern should return false.");
	}

	[TestMethod]
	public void Contains_BothEmpty_ReturnsFalse()
	{
		// Arrange
		string subject = "";
		string pattern = "";

		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsFalse(result, "Both empty strings should return false.");
	}

	#endregion

	#region Contains With Score Tests

	[TestMethod]
	public void Contains_WithScore_ExactMatch_ReturnsTrueWithHighScore()
	{
		// Arrange
		string subject = "hello";
		string pattern = "hello";

		// Act
		bool result = Fuzzy.Contains(subject, pattern, out int score);

		// Assert
		Assert.IsTrue(result, "Exact match should return true.");
		Assert.IsGreaterThan(0, score, "Exact match should have a positive score.");
	}

	[TestMethod]
	public void Contains_WithScore_SubsequenceMatch_ReturnsTrueWithPositiveScore()
	{
		// Arrange
		string subject = "hello world";
		string pattern = "hlowrd";

		// Act
		bool result = Fuzzy.Contains(subject, pattern, out int score);

		// Assert
		Assert.IsTrue(result, "Subsequence match should return true.");
		Assert.IsGreaterThan(0, score, "Subsequence match should have a positive score.");
	}

	[TestMethod]
	public void Contains_WithScore_NoMatch_ReturnsFalseWithLowerScore()
	{
		// Arrange
		string subject = "hello";
		string pattern = "world";

		// Act
		bool result = Fuzzy.Contains(subject, pattern, out _);

		// Assert
		Assert.IsFalse(result, "Non-matching pattern should return false.");
		// Score may be negative or 0 depending on how close the match was
	}

	[TestMethod]
	public void Contains_WithScore_AdjacentMatches_ScoresHigherThanNonAdjacentMatches()
	{
		// Arrange
		string subject1 = "hworld"; // adjacent matches for "hw"
		string subject2 = "hiworld";   // non-adjacent matches for "hw"
		string pattern = "hw";

		// Act
		Fuzzy.Contains(subject1, pattern, out int score1);
		Fuzzy.Contains(subject2, pattern, out int score2);

		// Assert
		Assert.IsGreaterThan(score2, score1, "Adjacent matches should score higher");
	}

	[TestMethod]
	public void Contains_WithScore_MatchAfterSeparator_GetsBonus()
	{
		// Arrange
		string subject = "hello_world";  // 'w' is after separator '_'
		string pattern = "hw";

		// Act
		bool result = Fuzzy.Contains(subject, pattern, out int score);

		// Assert
		Assert.IsTrue(result, "Match after separator should return true.");
		// The 'w' match should get a separation bonus
		Assert.IsGreaterThanOrEqualTo(Fuzzy.matchAfterSeparatorBonus, score, "Score should include separator bonus");
	}

	[TestMethod]
	public void Contains_WithScore_CamelCaseMatch_GetsBonus()
	{
		// Arrange
		string subject = "helloWorld";  // 'W' is at camelCase boundary
		string pattern = "hW";

		// Act
		bool result = Fuzzy.Contains(subject, pattern, out int score);

		// Assert
		Assert.IsTrue(result, "CamelCase match should return true.");
		// The 'W' match should get a camelCase bonus
		Assert.IsGreaterThanOrEqualTo(Fuzzy.camelCaseMatchBonus, score, "Score should include camelCase bonus");
	}

	[TestMethod]
	public void Contains_WithScore_LatePrefixMatch_ScoresLowerThanStartMatch()
	{
		// Arrange
		string pattern = "foo";

		// Act
		bool earlyResult = Fuzzy.Contains("foo", pattern, out int earlyScore);
		bool lateResult = Fuzzy.Contains("xxxxxxxxxxfoo", pattern, out int lateScore);

		// Assert
		Assert.IsTrue(earlyResult, "Start-position match should return true.");
		Assert.IsTrue(lateResult, "Late-position match should return true.");
		Assert.IsGreaterThan(lateScore, earlyScore, "Match at the start should score higher than a late prefix match.");
	}

	#endregion

	#region Apply Bonuses Tests

	[TestMethod]
	public void ApplyBonuses_PrevMatched_AddsAdjacentMatchBonus()
	{
		// Arrange
		bool prevMatched = true;
		bool prevLower = false;
		bool prevSeparator = false;
		bool isUpper = false;
		int initialScore = 0;

		// Act
		int result = Fuzzy.ApplyBonuses(prevMatched, prevLower, prevSeparator, isUpper, initialScore);

		// Assert
		Assert.AreEqual(Fuzzy.adjacentMatchBonus, result);
	}

	[TestMethod]
	public void ApplyBonuses_PrevSeparator_AddsMatchAfterSeparatorBonus()
	{
		// Arrange
		bool prevMatched = false;
		bool prevLower = false;
		bool prevSeparator = true;
		bool isUpper = false;
		int initialScore = 0;

		// Act
		int result = Fuzzy.ApplyBonuses(prevMatched, prevLower, prevSeparator, isUpper, initialScore);

		// Assert
		Assert.AreEqual(Fuzzy.matchAfterSeparatorBonus, result);
	}

	[TestMethod]
	public void ApplyBonuses_CamelCaseBoundary_AddsCamelCaseMatchBonus()
	{
		// Arrange
		bool prevMatched = false;
		bool prevLower = true;
		bool prevSeparator = false;
		bool isUpper = true;
		int initialScore = 0;

		// Act
		int result = Fuzzy.ApplyBonuses(prevMatched, prevLower, prevSeparator, isUpper, initialScore);

		// Assert
		Assert.AreEqual(Fuzzy.camelCaseMatchBonus, result);
	}

	[TestMethod]
	public void ApplyBonuses_AllBonusesApply_AddsAllBonuses()
	{
		// Arrange
		bool prevMatched = true;
		bool prevLower = true;
		bool prevSeparator = true;
		bool isUpper = true;
		int initialScore = 0;
		int expectedBonus = Fuzzy.adjacentMatchBonus + Fuzzy.matchAfterSeparatorBonus + Fuzzy.camelCaseMatchBonus;

		// Act
		int result = Fuzzy.ApplyBonuses(prevMatched, prevLower, prevSeparator, isUpper, initialScore);

		// Assert
		Assert.AreEqual(expectedBonus, result);
	}

	[TestMethod]
	public void ApplyBonuses_NoBonusesApply_ScoreUnchanged()
	{
		// Arrange
		bool prevMatched = false;
		bool prevLower = false;
		bool prevSeparator = false;
		bool isUpper = false;
		int initialScore = 5;

		// Act
		int result = Fuzzy.ApplyBonuses(prevMatched, prevLower, prevSeparator, isUpper, initialScore);

		// Assert
		Assert.AreEqual(initialScore, result);
	}

	#endregion

	#region Penalize Non-Pattern Characters Tests

	[TestMethod]
	public void PenalizeNonPatternCharacters_FirstPatternChar_AppliesPrefixPenalty()
	{
		// Arrange
		int initialScore = 10;
		int patternIdx = 0;
		int strIdx = 3;  // 3 chars before first match
		int expectedPenalty = -3;

		// Act
		int result = Fuzzy.PenalizeNonPatternCharacters(initialScore, patternIdx, strIdx);

		// Assert
		Assert.AreEqual(initialScore + expectedPenalty, result);
	}

	[TestMethod]
	public void PenalizeNonPatternCharacters_FirstPatternChar_CapsPrefixPenalty()
	{
		// Arrange
		int initialScore = 10;
		int patternIdx = 0;
		int strIdx = 10;
		int expectedPenalty = -5;

		// Act
		int result = Fuzzy.PenalizeNonPatternCharacters(initialScore, patternIdx, strIdx);

		// Assert
		Assert.AreEqual(initialScore + expectedPenalty, result);
	}

	[TestMethod]
	public void PenalizeNonPatternCharacters_NotFirstPatternChar_NoChange()
	{
		// Arrange
		int initialScore = 10;
		int patternIdx = 1;  // Not the first pattern character
		int strIdx = 3;

		// Act
		int result = Fuzzy.PenalizeNonPatternCharacters(initialScore, patternIdx, strIdx);

		// Assert
		Assert.AreEqual(initialScore, result);
	}

	#endregion

	#region Calculate Score Tests

	[TestMethod]
	public void CalculateScore_ExactMatch_HighScoreAndPatternPresent()
	{
		// Arrange
		string subject = "test";
		string pattern = "test";

		// Act
		int score = Fuzzy.CalculateScore(subject, pattern, out bool patternPresent);

		// Assert
		Assert.IsTrue(patternPresent, "Pattern should be present for exact match.");
		Assert.IsGreaterThan(0, score, "Exact match should have a positive score.");
	}

	[TestMethod]
	public void CalculateScore_NoMatch_LowScoreAndPatternNotPresent()
	{
		// Arrange
		string subject = "test";
		string pattern = "xyz";

		// Act
		int score = Fuzzy.CalculateScore(subject, pattern, out bool patternPresent);

		// Assert
		Assert.IsFalse(patternPresent, "Pattern should not be present when there is no match.");
		Assert.IsLessThan(0, score, "Non-matching pattern should have a negative score.");
	}

	[TestMethod]
	public void CalculateScore_PartialMatch_IntermediateScoreAndPatternNotPresent()
	{
		// Arrange
		string subject = "testing";
		string pattern = "txs";  // t and s match but x doesn't

		// Act

		_ = Fuzzy.CalculateScore(subject, pattern, out bool patternPresent);

		// Assert
		Assert.IsFalse(patternPresent, "Pattern should not be fully present for partial match.");
	}

	[TestMethod]
	public void CalculateScore_EmptyPattern_ZeroScoreAndPatternPresent()
	{
		// Arrange
		string subject = "test";
		string pattern = "";

		// Act
		int score = Fuzzy.CalculateScore(subject, pattern, out bool patternPresent);

		// Assert
		Assert.IsTrue(patternPresent, "Empty pattern is always considered present.");
		Assert.AreEqual(0, score);      // No characters to match, so score is 0
	}

	[TestMethod]
	public void CalculateScore_LongUnmatchedPrefix_PenaltyFlattensAtTheCap()
	{
		// Arrange: the same single-character match, preceded by ever more junk
		string pattern = "y";

		// Act
		int atCap = Fuzzy.CalculateScore("xxxxxy", pattern, out bool atCapPresent);
		int pastCap = Fuzzy.CalculateScore("xxxxxxxxxxxxy", pattern, out bool pastCapPresent);
		int wellPastCap = Fuzzy.CalculateScore(new string('x', 100) + "y", pattern, out bool wellPastCapPresent);

		// Assert: all still match, and the prefix cost stops growing once the cap is reached
		Assert.IsTrue(atCapPresent, "The pattern is present regardless of the prefix length.");
		Assert.IsTrue(pastCapPresent, "The pattern is present regardless of the prefix length.");
		Assert.IsTrue(wellPastCapPresent, "The pattern is present regardless of the prefix length.");

		Assert.AreEqual(atCap, pastCap, "A prefix beyond the cap threshold must not cost any more than one at it.");
		Assert.AreEqual(atCap, wellPastCap, "The prefix penalty must stay flat however long the prefix grows.");
	}

	[TestMethod]
	[DataRow(5)]
	[DataRow(20)]
	[DataRow(100)]
	public void CalculateScore_ReplacedFirstLetter_KeepsThePrefixPenaltyCapped(int gapLength)
	{
		// Arrange: both subjects end in the same "_ab" alignment. The second also starts with a stray copy of the
		// pattern's first letter, which is provisionally matched and then replaced by the better-placed "a" in
		// "_ab", so everything before that "a" is prefix in both.
		string gap = new('x', gapLength);
		string pattern = "ab";

		// Act
		int withoutStrayLetter = Fuzzy.CalculateScore(gap + "_ab", pattern, out bool withoutPresent);
		int withStrayLetter = Fuzzy.CalculateScore("a" + gap + "_ab", pattern, out bool withPresent);

		// Assert
		Assert.IsTrue(withoutPresent, "The pattern is present.");
		Assert.IsTrue(withPresent, "The pattern is present.");
		Assert.AreEqual(withoutStrayLetter, withStrayLetter,
			"A replaced first letter is prefix, so it must cost no more than the capped prefix penalty.");
	}

	[TestMethod]
	public void Score_StrayEarlyFirstLetter_DoesNotSinkAPathMatch()
	{
		// Act: the same "_test" match, with and without a 't' early in the path
		int withStrayLetter = Fuzzy.CalculateScore("tools/build/scripts/unit_test", "test", out _);
		int withoutStrayLetter = Fuzzy.CalculateScore("docs/build/scripts/unit_test", "test", out _);

		// Assert
		Assert.AreEqual(withoutStrayLetter, withStrayLetter,
			"An early copy of the first letter that the match moves past must not cost more than the prefix cap.");
	}

	[TestMethod]
	public void CalculateScore_PrefixPenalty_NeverExceedsTheDocumentedCap()
	{
		// Arrange: a single-character pattern matched at the very end earns no bonuses, so the prefix
		// penalty is the only thing moving the score and the cap is directly observable as a floor
		string pattern = "y";

		// Act & Assert
		for (int prefixLength = 1; prefixLength <= 20; prefixLength++)
		{
			int score = Fuzzy.CalculateScore(new string('x', prefixLength) + "y", pattern, out _);

			Assert.IsGreaterThanOrEqualTo(Fuzzy.maxPrefixPenalty, score,
				$"A prefix of {prefixLength} characters scored {score}, beyond the documented cap of {Fuzzy.maxPrefixPenalty}.");
		}
	}

	[TestMethod]
	public void CalculateScore_LongerPrefix_NeverScoresHigherThanAShorterOne()
	{
		// Arrange
		string pattern = "y";
		int previous = Fuzzy.CalculateScore("y", pattern, out _);

		// Act & Assert: the penalty is monotonic — a longer prefix is never rewarded, only flattened
		for (int prefixLength = 1; prefixLength <= 20; prefixLength++)
		{
			int score = Fuzzy.CalculateScore(new string('x', prefixLength) + "y", pattern, out _);
			Assert.IsLessThanOrEqualTo(previous, score,
				$"A prefix of {prefixLength} characters scored higher than the shorter prefix before it.");
			previous = score;
		}
	}

	[TestMethod]
	public void CalculateScore_NonMatchingSubject_StillReflectsHowMuchWasSkipped()
	{
		// Arrange: the pattern appears in neither subject, so the prefix refund must not apply
		string pattern = "y";

		// Act
		int shortSubject = Fuzzy.CalculateScore("xxx", pattern, out bool shortPresent);
		int longSubject = Fuzzy.CalculateScore("xxxxxxxxxxxx", pattern, out bool longPresent);

		// Assert
		Assert.IsFalse(shortPresent, "The pattern is not present in a subject without it.");
		Assert.IsFalse(longPresent, "The pattern is not present in a subject without it.");
		Assert.IsLessThan(shortSubject, longSubject, "A longer non-matching subject should still score lower.");
	}

	#endregion

	#region Unicode Normalization Tests

	// "café" precomposed (NFC): the accented letter is a single code point U+00E9.
	private const string PrecomposedCafe = "café";

	// "café" decomposed (NFD): a plain 'e' followed by U+0301 COMBINING ACUTE ACCENT.
	private const string DecomposedCafe = "café";

	[TestMethod]
	public void Contains_DecomposedSubject_MatchesPrecomposedPattern()
	{
		// Act
		bool result = Fuzzy.Contains(DecomposedCafe, PrecomposedCafe);

		// Assert
		Assert.IsTrue(result, "A decomposed (NFD) subject should match its canonically equivalent precomposed (NFC) pattern.");
	}

	[TestMethod]
	public void Contains_PrecomposedSubject_MatchesDecomposedPattern()
	{
		// Act
		bool result = Fuzzy.Contains(PrecomposedCafe, DecomposedCafe);

		// Assert
		Assert.IsTrue(result, "A precomposed (NFC) subject should match its canonically equivalent decomposed (NFD) pattern.");
	}

	[TestMethod]
	public void Contains_WithScore_CanonicallyEquivalentForms_ScoreIdentically()
	{
		// Act
		Fuzzy.Contains(PrecomposedCafe, PrecomposedCafe, out int precomposedScore);
		Fuzzy.Contains(DecomposedCafe, PrecomposedCafe, out int decomposedScore);

		// Assert
		Assert.AreEqual(precomposedScore, decomposedScore, "Canonically equivalent text should produce the same score.");
	}

	[TestMethod]
	public void Contains_DecomposedSubject_StillRejectsNonMatchingPattern()
	{
		// Act
		bool result = Fuzzy.Contains(DecomposedCafe, "zzz");

		// Assert
		Assert.IsFalse(result, "Normalization should not turn a non-match into a match.");
	}

	[TestMethod]
	public void Contains_MalformedUnicode_ComparesAsGivenWithoutThrowing()
	{
		// Arrange: a lone high surrogate is not well-formed Unicode and cannot be normalized.
		string subject = "caf\uD83D";

		// Act
		bool result = Fuzzy.Contains(subject, "caf");

		// Assert
		Assert.IsTrue(result, "Text that cannot be normalized should still be matched as it was given.");
	}

	[TestMethod]
	[DataRow("a\uFFFEb", "ab")]
	[DataRow("abc", "\uFFFE")]
	[DataRow("caf\u00E9\uFFFE", "caf\u00E9")]
	public void Contains_ByteSwappedBom_DoesNotThrow(string subject, string pattern)
	{
		// Act: U+FFFE is what a byte-swapped BOM decodes to, and string.Normalize rejects it.
		bool result = Fuzzy.Contains(subject, pattern);
		bool scored = Fuzzy.Contains(subject, pattern, out _);

		// Assert
		Assert.AreEqual(result, scored, "Both overloads must agree.");
	}

	[TestMethod]
	public void Contains_DecomposedSubjectWithByteSwappedBom_StillMatchesPrecomposedPattern()
	{
		// Act
		bool result = Fuzzy.Contains(DecomposedCafe + "\uFFFE", PrecomposedCafe);
		bool scored = Fuzzy.Contains(DecomposedCafe + "\uFFFE", PrecomposedCafe, out _);

		// Assert
		Assert.IsTrue(result, "A U+FFFE must not switch off normalization for the rest of the subject.");
		Assert.IsTrue(scored, "The scoring overload must agree that the normalized text is present.");
	}

	[TestMethod]
	public void Contains_DecomposedSubjectWithLoneSurrogate_StillMatchesPrecomposedPattern()
	{
		// Act
		bool result = Fuzzy.Contains(DecomposedCafe + " \uD800", PrecomposedCafe);

		// Assert
		Assert.IsTrue(result, "An unrelated lone surrogate must not switch off normalization for the rest of the subject.");
	}

	[TestMethod]
	public void Contains_WithScore_DecomposedSubjectWithLoneSurrogate_StillMatchesPrecomposedPattern()
	{
		// Act
		bool result = Fuzzy.Contains(DecomposedCafe + " \uD800", PrecomposedCafe, out _);

		// Assert
		Assert.IsTrue(result, "The scoring overload must agree that the normalized text is present.");
	}

	[TestMethod]
	public void Contains_PatternWithLoneSurrogate_IsStillNormalized()
	{
		// Act
		bool result = Fuzzy.Contains(PrecomposedCafe + " \uDC00", DecomposedCafe + " \uDC00");

		// Assert
		Assert.IsTrue(result, "A lone surrogate in the pattern must not switch off normalization for the rest of it.");
	}

	[TestMethod]
	public void NormalizeForComparison_LoneSurrogate_KeepsItInPlaceAndNormalizesAroundIt()
	{
		// Act
		string result = Fuzzy.NormalizeForComparison(DecomposedCafe + "\uD800" + DecomposedCafe + "\uD83D\uDE01").ToString();

		// Assert
		Assert.AreEqual(PrecomposedCafe + "\uD800" + PrecomposedCafe + "\uD83D\uDE01", result);
	}

	// Lone surrogates cannot go in a DataRow: attribute metadata replaces them with U+FFFD. Index into this instead.
	private static readonly (string Subject, string Pattern)[] UnnormalizableInputs =
	[
		("a\uD800b", "ab"),
		("Caf\u00E9 menu\uFFFE", "cm"),
		("Party \uD83C", "pa"),
		("Caf\u00E9", "c\uDC00"),
	];

	[TestMethod]
	[DataRow(0)]
	[DataRow(1)]
	[DataRow(2)]
	[DataRow(3)]
	public void Contains_TextThatCannotBeNormalized_RaisesNoException(int index)
	{
		(string subject, string pattern) = UnnormalizableInputs[index];

		// Arrange: count exceptions thrown on this thread only, since other tests run in parallel.
		int threadId = Environment.CurrentManagedThreadId;
		int thrown = 0;
		void OnFirstChance(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
		{
			if (Environment.CurrentManagedThreadId == threadId)
			{
				Interlocked.Increment(ref thrown);
			}
		}

		AppDomain.CurrentDomain.FirstChanceException += OnFirstChance;
		try
		{
			// Act
			Fuzzy.Contains(subject, pattern);
			Fuzzy.Contains(subject, pattern, out _);
		}
		finally
		{
			AppDomain.CurrentDomain.FirstChanceException -= OnFirstChance;
		}

		// Assert
		Assert.AreEqual(0, thrown, "Text with a lone surrogate or U+FFFE must go straight to run-wise normalization, not through a throw and catch.");
	}

	[TestMethod]
	public void HasUnnormalizableCodeUnit_FindsLoneSurrogatesAndByteSwappedBom()
	{
		// Assert
		Assert.IsFalse(Fuzzy.HasUnnormalizableCodeUnit(string.Empty));
		Assert.IsFalse(Fuzzy.HasUnnormalizableCodeUnit("Caf\u00E9"));
		Assert.IsFalse(Fuzzy.HasUnnormalizableCodeUnit("x\uD83D\uDE01y"), "A surrogate pair is well-formed.");
		Assert.IsTrue(Fuzzy.HasUnnormalizableCodeUnit("a\uD800"), "Trailing lone high surrogate.");
		Assert.IsTrue(Fuzzy.HasUnnormalizableCodeUnit("\uDC00a"), "Leading lone low surrogate.");
		Assert.IsTrue(Fuzzy.HasUnnormalizableCodeUnit("\uDE01\uD83D"), "A pair in the wrong order.");
		Assert.IsTrue(Fuzzy.HasUnnormalizableCodeUnit("a\uFFFE"), "A byte-swapped BOM.");
	}

	#endregion

	#region Case Pair Tests

	[TestMethod]
	[DataRow("\u03D1", "\u03F4")] // ϑ / ϴ
	[DataRow("\u01F0", "J\u030C")] // ǰ / J̌
	[DataRow("\u0390", "\u03AA\u0301")] // ΐ / Ϊ́
	[DataRow("\u03B0", "\u03AB\u0301")] // ΰ / Ϋ́
	[DataRow("\u1E96", "H\u0331")] // ẖ / H̱
	[DataRow("\u1E97", "T\u0308")] // ẗ / T̈
	[DataRow("\u1E98", "W\u030A")] // ẘ / W̊
	[DataRow("\u1E99", "Y\u030A")] // ẙ / Y̊
	[DataRow("\u1F50", "\u03A5\u0313")] // ὐ / Υ̓
	[DataRow("\u1F52", "\u03A5\u0313\u0300")] // ὒ / Υ̓̀
	[DataRow("\u1F54", "\u03A5\u0313\u0301")] // ὔ / Υ̓́
	[DataRow("\u1F56", "\u03A5\u0313\u0342")] // ὖ / Υ̓͂
	public void Contains_LettersThatDifferOnlyInCase_Match(string lower, string upper)
	{
		// Act
		bool upperInLower = Fuzzy.Contains(lower, upper);
		bool lowerInUpper = Fuzzy.Contains(upper, lower);
		bool upperInLowerScored = Fuzzy.Contains("x" + lower + "y", upper, out _);
		bool lowerInUpperScored = Fuzzy.Contains("x" + upper + "y", lower, out _);

		// Assert
		Assert.IsTrue(upperInLower, "The uppercase form should match the lowercase subject.");
		Assert.IsTrue(lowerInUpper, "The lowercase form should match the uppercase subject.");
		Assert.IsTrue(upperInLowerScored, "The scoring overload should agree for the lowercase subject.");
		Assert.IsTrue(lowerInUpperScored, "The scoring overload should agree for the uppercase subject.");
	}

	[TestMethod]
	public void Contains_SplitLetter_StillNeedsItsMarks()
	{
		// Act: splitting ǰ into j and a caron must not let a bare j or a different mark match it.
		bool bareLetterInSplit = Fuzzy.Contains("\u01F0", "J");
		bool otherMark = Fuzzy.Contains("\u01F0", "J\u0301");

		// Assert
		Assert.IsTrue(bareLetterInSplit, "A pattern can stop before the mark, like any fuzzy prefix.");
		Assert.IsFalse(otherMark, "A different combining mark must not match the caron.");
	}

	[TestMethod]
	public void CaselessCompositeSplit_CoversEveryLetterWhoseOtherCaseIsNotPrecomposed()
	{
		static bool HasCasePartner(char c) => char.ToLowerInvariant(c) != c || char.ToUpperInvariant(c) != c;

		List<string> missing = [];
		for (int code = 0; code <= 0xFFFF; code++)
		{
			char c = (char)code;
			if (char.IsSurrogate(c) || c == '\u0130')
			{
				continue;
			}

			System.Globalization.UnicodeCategory category = char.GetUnicodeCategory(c);
			if (category is not (System.Globalization.UnicodeCategory.LowercaseLetter
				or System.Globalization.UnicodeCategory.UppercaseLetter
				or System.Globalization.UnicodeCategory.TitlecaseLetter))
			{
				continue;
			}

			string text = c.ToString();
			string decomposed = text.Normalize(System.Text.NormalizationForm.FormD);
			if (text.Normalize(System.Text.NormalizationForm.FormC) != text || decomposed.Length < 2 || HasCasePartner(c))
			{
				continue;
			}

			string? expected = null;
			for (int end = decomposed.Length - 1; end >= 1; end--)
			{
				string head = decomposed[..end].Normalize(System.Text.NormalizationForm.FormC);
				if (head.Length == 1 && HasCasePartner(head[0]))
				{
					expected = head + decomposed[end..];
					break;
				}
			}

			if (Fuzzy.CaselessCompositeSplit(c) != expected)
			{
				missing.Add($"U+{code:X4}");
			}
		}

		Assert.IsEmpty(missing, "Table disagrees with the rule for: " + string.Join(", ", missing));
	}

	#endregion

	#region Surrogate Pair Tests

	// U+1F601 GRINNING FACE WITH SMILING EYES, a supplementary-plane character stored as the
	// surrogate pair U+D83D U+DE01.
	private const string Emoji = "😁";
	private const string LoneHighSurrogate = "\uD83D";
	private const string LoneLowSurrogate = "\uDE01";

	[TestMethod]
	public void Contains_LoneHighSurrogatePattern_DoesNotMatchHalfOfASurrogatePair()
	{
		// Act
		bool result = Fuzzy.Contains($"x{Emoji}y", LoneHighSurrogate);

		// Assert
		Assert.IsFalse(result, "An unpaired high surrogate must not match the leading half of an unrelated surrogate pair.");
	}

	[TestMethod]
	public void Contains_LoneLowSurrogatePattern_DoesNotMatchHalfOfASurrogatePair()
	{
		// Act
		bool result = Fuzzy.Contains($"x{Emoji}y", LoneLowSurrogate);

		// Assert
		Assert.IsFalse(result, "An unpaired low surrogate must not match the trailing half of an unrelated surrogate pair.");
	}

	[TestMethod]
	public void Contains_WithScore_LoneHighSurrogatePattern_IsNotReportedAsPresent()
	{
		// Act
		bool result = Fuzzy.Contains($"x{Emoji}y", LoneHighSurrogate, out _);

		// Assert
		Assert.IsFalse(result, "The scoring overload must agree that an unpaired surrogate is not present.");
	}

	[TestMethod]
	public void Contains_SurrogatePairPattern_DoesNotMatchALoneSurrogateInTheSubject()
	{
		// Act
		bool result = Fuzzy.Contains($"x{LoneHighSurrogate}y", Emoji);

		// Assert
		Assert.IsFalse(result, "A whole surrogate pair must not match an unpaired surrogate in the subject.");
	}

	[TestMethod]
	public void Contains_SurrogatePairPattern_MatchesTheSameSurrogatePair()
	{
		// Act
		bool result = Fuzzy.Contains($"x{Emoji}y", Emoji);

		// Assert
		Assert.IsTrue(result, "A surrogate pair should still match itself.");
	}

	[TestMethod]
	public void Contains_LoneSurrogatePattern_MatchesTheSameLoneSurrogate()
	{
		// Act
		bool result = Fuzzy.Contains($"x{LoneHighSurrogate}y", LoneHighSurrogate);

		// Assert
		Assert.IsTrue(result, "An unpaired surrogate should still match the same unpaired surrogate.");
	}

	[TestMethod]
	public void Contains_PatternSpanningASurrogatePair_MatchesTheSurroundingCharacters()
	{
		// Act
		bool result = Fuzzy.Contains($"x{Emoji}y", $"x{Emoji}y");

		// Assert
		Assert.IsTrue(result, "A supplementary-plane character adjacent to other matchable characters should match in sequence.");
	}

	[TestMethod]
	public void Contains_SurrogatePairPattern_DoesNotMatchADifferentSurrogatePair()
	{
		// Arrange: U+1F600 GRINNING FACE shares its high surrogate with U+1F601 but differs in the low surrogate.
		string otherEmoji = "😀";

		// Act
		bool result = Fuzzy.Contains($"x{otherEmoji}y", Emoji);

		// Assert
		Assert.IsFalse(result, "Two supplementary-plane characters sharing a high surrogate are still different characters.");
	}

	[TestMethod]
	public void Contains_WithScore_SupplementaryPlanePrefix_PenalizedPerCharacterNotPerCodeUnit()
	{
		// Arrange: both subjects have exactly three unmatched characters before the match, but the emoji prefix
		// occupies six UTF-16 code units rather than three.
		string emojiSubject = $"{Emoji}{Emoji}{Emoji}y";
		string asciiSubject = "abcy";

		// Act
		Fuzzy.Contains(emojiSubject, "y", out int emojiScore);
		Fuzzy.Contains(asciiSubject, "y", out int asciiScore);

		// Assert
		Assert.AreEqual(asciiScore, emojiScore, "The prefix penalty should count skipped characters, not their UTF-16 width.");
	}

	[TestMethod]
	public void Contains_WithScore_SupplementaryPlanePrefix_DoesNotExceedTheUncappedPenalty()
	{
		// Arrange: two skipped codepoints occupy four UTF-16 code units, which is still under the penalty cap,
		// so a code-unit count would show through as a larger penalty rather than being hidden by the cap.
		string emojiSubject = $"{Emoji}{Emoji}y";

		// Act
		Fuzzy.Contains(emojiSubject, "y", out int emojiScore);
		Fuzzy.Contains("aby", "y", out int asciiScore);

		// Assert
		Assert.AreEqual(asciiScore, emojiScore, "Two skipped supplementary-plane characters should cost the same as two skipped ASCII characters.");
	}

	// Supplementary-plane letters with a case mapping, each stored as a surrogate pair.
	private const string DeseretCapitalLongI = "\U00010400";
	private const string DeseretSmallLongI = "\U00010428";
	private const string DeseretCapitalLongE = "\U00010401";
	private const string DeseretSmallLongE = "\U00010429";
	private const string AdlamCapitalAlif = "\U0001E900";
	private const string AdlamSmallAlif = "\U0001E922";
	private const string OsageCapitalAOsage = "\U000104B0\U000104B1";
	private const string OsageSmallAOsage = "\U000104D8\U000104D9";

	[TestMethod]
	[DataRow(DeseretCapitalLongI, DeseretSmallLongI, DisplayName = "Deseret, uppercase subject")]
	[DataRow(DeseretSmallLongI, DeseretCapitalLongI, DisplayName = "Deseret, lowercase subject")]
	[DataRow(AdlamCapitalAlif, AdlamSmallAlif, DisplayName = "Adlam, uppercase subject")]
	[DataRow(AdlamSmallAlif, AdlamCapitalAlif, DisplayName = "Adlam, lowercase subject")]
	[DataRow(OsageCapitalAOsage, OsageSmallAOsage, DisplayName = "Osage, uppercase subject")]
	public void Contains_SupplementaryPlaneLetterInOtherCase_ReturnsTrue(string subject, string pattern)
	{
		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsTrue(result, "Case is always ignored, including for letters outside the Basic Multilingual Plane.");
	}

	[TestMethod]
	[DataRow(DeseretCapitalLongI, DeseretSmallLongI, DisplayName = "Deseret")]
	[DataRow(AdlamCapitalAlif, AdlamSmallAlif, DisplayName = "Adlam")]
	[DataRow(OsageCapitalAOsage, OsageSmallAOsage, DisplayName = "Osage")]
	public void Contains_WithScore_SupplementaryPlaneLetterInOtherCase_ScoresLikeTheExactCaseMatch(string subject, string pattern)
	{
		// Act
		bool exactCase = Fuzzy.Contains($"x{subject}y", subject, out int exactCaseScore);
		bool otherCase = Fuzzy.Contains($"x{subject}y", pattern, out int otherCaseScore);

		// Assert
		Assert.IsTrue(exactCase, "The exact-case pattern should match.");
		Assert.IsTrue(otherCase, "The other-case pattern should match.");
		Assert.AreEqual(exactCaseScore, otherCaseScore, "Ignoring case must not change the score.");
	}

	[TestMethod]
	public void Contains_SupplementaryPlaneLetter_DoesNotMatchADifferentLetterInOtherCase()
	{
		// Act
		bool result = Fuzzy.Contains(DeseretCapitalLongE, DeseretSmallLongI);

		// Assert
		Assert.IsFalse(result, "Ignoring case must not make two different supplementary-plane letters equal.");
	}

	[TestMethod]
	[DataRow("ab" + DeseretCapitalLongI, DeseretSmallLongI, "abC", DisplayName = "Deseret capital, lowercase pattern")]
	[DataRow("ab" + DeseretCapitalLongI, DeseretCapitalLongI, "abC", DisplayName = "Deseret capital, uppercase pattern")]
	[DataRow("ab\U000104B0", "\U000104B0", "abC", DisplayName = "Osage capital")]
	[DataRow(DeseretSmallLongE + DeseretSmallLongE + DeseretCapitalLongI, DeseretCapitalLongI, "abC", DisplayName = "Deseret lower, lower, upper")]
	[DataRow(DeseretSmallLongE + "C", "c", "aC", DisplayName = "Deseret lowercase before a basic-plane capital")]
	public void Contains_WithScore_SupplementaryPlaneCamelCaseBoundary_ScoresLikeTheBasicPlaneBoundary(string subject, string pattern, string basicPlaneSubject)
	{
		// Arrange
		bool basicPlane = Fuzzy.Contains(basicPlaneSubject, "c", out int basicPlaneScore);

		// Act
		bool result = Fuzzy.Contains(subject, pattern, out int score);

		// Assert
		Assert.IsTrue(basicPlane, "The basic-plane pattern should match.");
		Assert.IsTrue(result, "The pattern should match.");
		Assert.AreEqual(basicPlaneScore, score, "A supplementary-plane camelCase boundary must earn the same bonus as a basic-plane one.");
	}

	[TestMethod]
	[DataRow("q\u0303Bar", "qBar", DisplayName = "q + combining tilde")]
	[DataRow("\u1ECD\u0300Bar", "oBar", DisplayName = "Yoruba o with dot below + combining grave")]
	[DataRow("q\u0303\u0301Bar", "qBar", DisplayName = "Two stacked combining marks")]
	[DataRow("q\u20DDBar", "qBar", DisplayName = "Enclosing mark")]
	[DataRow("Q\u0303Bar", "QBar", DisplayName = "Mark after a capital: still no camelCase bonus")]
	[DataRow("q_\u0301Bar", "q_Bar", DisplayName = "Mark after a separator keeps the separator bonus")]
	[DataRow("q7\u0303Bar", "q7Bar", DisplayName = "Mark after a digit keeps the digit boundary")]
	public void Contains_WithScore_CapitalAfterACombiningMark_ScoresLikeWithoutTheMark(string subject, string unmarkedSubject)
	{
		// Arrange
		bool unmarked = Fuzzy.Contains(unmarkedSubject, "b", out int unmarkedScore);

		// Act
		bool result = Fuzzy.Contains(subject, "b", out int score);

		// Assert
		Assert.IsTrue(unmarked, "The unmarked subject should match.");
		Assert.IsTrue(result, "The marked subject should match.");
		Assert.AreEqual(unmarkedScore, score, "A combining mark must carry the state of the letter it attaches to.");
	}

	[TestMethod]
	[DataRow("AQ\u0303qQ", "AQqQ", "q", DisplayName = "Mark between a capital and its doubled copy")]
	[DataRow("Addres\u0303sSpace", "AddressSpace", "sp", DisplayName = "Mark inside the doubled s of Address")]
	[DataRow("Addres\u0303Space", "AddresSpace", "sp", DisplayName = "Mark with no doubled letter")]
	public void Contains_WithScore_CombiningMarkBetweenADoubledLetter_ScoresLikeWithoutTheMark(string subject, string unmarkedSubject, string pattern)
	{
		// Arrange
		bool unmarked = Fuzzy.Contains(unmarkedSubject, pattern, out int unmarkedScore);

		// Act
		bool result = Fuzzy.Contains(subject, pattern, out int score);

		// Assert
		Assert.IsTrue(unmarked, "The unmarked subject should match.");
		Assert.IsTrue(result, "The marked subject should match.");
		Assert.AreEqual(unmarkedScore, score, "A mark between two copies of a letter must not stop the later copy taking the match (#142).");
	}

	[TestMethod]
	public void Contains_InsertingANonComposingMarkAfterAnyLetter_NeverChangesTheResultOrScore()
	{
		// Arrange: U+0332 COMBINING LOW LINE has no precomposed form with any of these letters, so it survives
		// normalization and must be skipped exactly as if it were absent.
		const string alphabet = "abAB_x1";
		const char mark = '\u0332';
		Random random = new(142);

		for (int i = 0; i < 20000; i++)
		{
			string subject = RandomString(random, alphabet, random.Next(1, 8));
			string pattern = RandomString(random, alphabet, random.Next(1, 4));
			int insertAt = random.Next(1, subject.Length + 1);
			string marked = subject.Insert(insertAt, mark.ToString());

			// Act
			bool result = Fuzzy.Contains(subject, pattern, out int score);
			bool markedResult = Fuzzy.Contains(marked, pattern, out int markedScore);

			// Assert
			Assert.AreEqual(result, markedResult, $"A mark after index {insertAt - 1} of \"{subject}\" changed the match of \"{pattern}\".");
			Assert.AreEqual(score, markedScore, $"A mark after index {insertAt - 1} of \"{subject}\" changed the score of \"{pattern}\".");
		}
	}

	[TestMethod]
	[DataRow("q\u0303Bar", "q\u0303", true, DisplayName = "A mark the pattern asks for is matched")]
	[DataRow("q\u0303Bar", "q\u0303b", true, DisplayName = "A matched mark, then the capital after it")]
	[DataRow("qBar", "q\u0303", false, DisplayName = "A mark the subject lacks is not matched")]
	[DataRow("q\u0301Bar", "q\u0303", false, DisplayName = "A different mark is not matched")]
	public void Contains_CombiningMarkInPattern_MustBePresent(string subject, string pattern, bool expected) =>
		Assert.AreEqual(expected, Fuzzy.Contains(subject, pattern));

	[TestMethod]
	[DataRow("\u0301", true, DisplayName = "Nonspacing mark")]
	[DataRow("\u0903", true, DisplayName = "Spacing combining mark")]
	[DataRow("\u20DD", true, DisplayName = "Enclosing mark")]
	[DataRow("\U0001D167", true, DisplayName = "Supplementary-plane nonspacing mark")]
	[DataRow("a", false, DisplayName = "Letter")]
	[DataRow("_", false, DisplayName = "Separator")]
	public void IsCombiningMark_ClassifiesTheWholeCodepoint(string value, bool expected)
	{
		Assert.IsNotNull(value);
		Assert.AreEqual(expected, Fuzzy.IsCombiningMark(value, 0, value.Length));
	}

	[TestMethod]
	public void IsCombiningMark_SupplementaryPlaneCodepoint_DoesNotAllocate()
	{
		string value = "\U0001F600\U0001D167";
		_ = Fuzzy.IsCombiningMark(value, 0, 2);

		long before = GC.GetAllocatedBytesForCurrentThread();
		for (int i = 0; i < 100; i++)
		{
			_ = Fuzzy.IsCombiningMark(value, 0, 2);
			_ = Fuzzy.IsCombiningMark(value, 2, 2);
		}

		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.AreEqual(0L, allocated, "Classifying a surrogate pair should not allocate.");
	}

	[TestMethod]
	public void Contains_WithScore_SupplementaryPlaneSubject_AllocationDoesNotGrowPerCodepoint()
	{
		// Each subject adds 40 more emoji. The normalized copy of the subject grows by 160 bytes, so anything
		// well beyond that means a per-codepoint allocation.
		string shorter = string.Concat(Enumerable.Repeat("\U0001F600", 40)) + "Map";
		string longer = string.Concat(Enumerable.Repeat("\U0001F600", 80)) + "Map";

		long shorterBytes = MeasureContainsAllocation(shorter, "map");
		long longerBytes = MeasureContainsAllocation(longer, "map");

		long growth = longerBytes - shorterBytes;
		Assert.IsTrue(growth <= 512, $"40 more emoji grew allocation by {growth} bytes per call ({shorterBytes} -> {longerBytes}).");
	}

	private static long MeasureContainsAllocation(string subject, string pattern)
	{
		const int calls = 50;
		_ = Fuzzy.Contains(subject, pattern, out _);

		long before = GC.GetAllocatedBytesForCurrentThread();
		for (int i = 0; i < calls; i++)
		{
			_ = Fuzzy.Contains(subject, pattern, out _);
		}

		return (GC.GetAllocatedBytesForCurrentThread() - before) / calls;
	}

	[TestMethod]
	public void Contains_WithScore_InsideASupplementaryPlaneCapitalRun_EarnsNoCamelCaseBonus()
	{
		// Arrange
		bool basicPlane = Fuzzy.Contains("ABC", "c", out int basicPlaneScore);

		// Act
		bool result = Fuzzy.Contains(DeseretCapitalLongE + DeseretCapitalLongE + DeseretCapitalLongI, DeseretSmallLongI, out int score);

		// Assert
		Assert.IsTrue(basicPlane, "The basic-plane pattern should match.");
		Assert.IsTrue(result, "The pattern should match.");
		Assert.AreEqual(basicPlaneScore, score, "A capital following capitals is not a camelCase boundary.");
	}

	#endregion

	#region Case Folding Tests

	[TestMethod]
	[DataRow("ΟΔΟΣ", "οδος")]
	[DataRow("bcaAσ", "ς")]
	[DataRow("bcaAσ", "Σ")]
	[DataRow("Μ", "µ")]
	[DataRow("οδος", "ΟΔΟΣ")]
	[DataRow("µ", "μ")]
	public void Contains_LettersWithMoreThanOneLowercaseForm_MatchIgnoringCase(string subject, string pattern)
	{
		// Act
		bool result = Fuzzy.Contains(subject, pattern);
		bool scoredResult = Fuzzy.Contains(subject, pattern, out _);

		// Assert
		Assert.IsTrue(result, $"\"{pattern}\" should match \"{subject}\" ignoring case.");
		Assert.IsTrue(scoredResult, $"The scoring overload should agree that \"{pattern}\" matches \"{subject}\".");
	}

	[TestMethod]
	[DataRow("İstanbul", "istanbul")]
	[DataRow("Istanbul", "İstanbul")]
	[DataRow("ı", "I")]
	[DataRow("İ", "i")]
	[DataRow("I", "ı")]
	[DataRow("i", "İ")]
	[DataRow("İ", "ı")]
	[DataRow("kırmızı", "kirmizi")]
	[DataRow("kırmızı", "KIRMIZI")]
	public void Contains_TurkishDottedAndDotlessI_MatchIgnoringCase(string subject, string pattern)
	{
		// Act
		bool result = Fuzzy.Contains(subject, pattern);
		bool scoredResult = Fuzzy.Contains(subject, pattern, out _);

		// Assert
		Assert.IsTrue(result, $"\"{pattern}\" should match \"{subject}\" ignoring case.");
		Assert.IsTrue(scoredResult, $"The scoring overload should agree that \"{pattern}\" matches \"{subject}\".");
	}

	[TestMethod]
	[DataRow("İstanbul", "x")]
	[DataRow("ı", "j")]
	public void Contains_TurkishDottedAndDotlessI_DoNotMatchOtherLetters(string subject, string pattern)
	{
		// Act
		bool result = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsFalse(result, $"\"{pattern}\" should not match \"{subject}\".");
	}

	[TestMethod]
	[System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lower-casing the pattern is one of the two case changes under test.")]
	public void Contains_ChangingThePatternsCase_NeverChangesTheResultOrScore()
	{
		// Arrange: an alphabet holding both sigma forms, the micro sign and the Greek mu alongside plain letters.
		const string alphabet = "abAσςΣµΜμ ";
		Random random = new(88);

		for (int i = 0; i < 20000; i++)
		{
			string subject = RandomString(random, alphabet, random.Next(0, 8));
			string pattern = RandomString(random, alphabet, random.Next(1, 4));

			// Act
			bool result = Fuzzy.Contains(subject, pattern, out int score);
			bool upperResult = Fuzzy.Contains(subject, pattern.ToUpperInvariant(), out int upperScore);
			bool lowerResult = Fuzzy.Contains(subject, pattern.ToLowerInvariant(), out int lowerScore);

			// Assert
			Assert.AreEqual(result, upperResult, $"Upper-casing pattern \"{pattern}\" changed the match against \"{subject}\".");
			Assert.AreEqual(result, lowerResult, $"Lower-casing pattern \"{pattern}\" changed the match against \"{subject}\".");
			Assert.AreEqual(score, upperScore, $"Upper-casing pattern \"{pattern}\" changed the score against \"{subject}\".");
			Assert.AreEqual(score, lowerScore, $"Lower-casing pattern \"{pattern}\" changed the score against \"{subject}\".");
		}
	}

	private static string RandomString(Random random, string alphabet, int length)
	{
		char[] chars = new char[length];
		for (int i = 0; i < length; i++)
		{
			chars[i] = alphabet[random.Next(alphabet.Length)];
		}

		return new string(chars);
	}

	#endregion

	#region Integration Tests

	[TestMethod]
	public void IntegrationTest_CompareScoredMatches_HighlightsQualityDifference()
	{
		// These tests compare different matches to ensure the scoring system
		// correctly identifies better matches with higher scores

		string[] subjects = [
			"FuzzyStringMatcher",
			"FunctionalStringManipulator",
			"FileSystemManager",
			"FastSorterModule"
		];

		string pattern = "fsm";
		Dictionary<string, int> scores = [];

		foreach (string subject in subjects)
		{
			Fuzzy.Contains(subject, pattern, out int score);
			scores[subject] = score;
		}

		// "FileSystemManager" should be the best match for "fsm"
		string bestMatch = scores.OrderByDescending(s => s.Value).First().Key;
		Assert.AreEqual("FileSystemManager", bestMatch);
	}

	[TestMethod]
	public void IntegrationTest_ScoresReflectMatchQuality()
	{
		// Test that match quality is reflected in scores
		string pattern = "sts";

		// Exact consecutive matches
		Fuzzy.Contains("tests", pattern, out int exactScore);

		// Separated matches
		Fuzzy.Contains("solutions to systems", pattern, out int separatedScore);

		// Mixed case with camelCase boundaries
		Fuzzy.Contains("shortToString", pattern, out int camelCaseScore);

		// Assert that exact consecutive matches score higher
		Assert.IsGreaterThan(separatedScore, exactScore, "Exact consecutive matches should score higher than separated matches.");

		// CamelCase boundaries should provide a bonus
		Assert.IsGreaterThan(separatedScore, camelCaseScore, "CamelCase matches should score higher than separated matches.");
	}

	#endregion

	#region Repeated Letter Tests

	private static int ScoreOf(string subject, string pattern)
	{
		Fuzzy.Contains(subject, pattern, out int score);
		return score;
	}

	[TestMethod]
	public void Score_RepeatedFirstLetter_ScoresBelowExactMatch()
	{
		Assert.IsGreaterThan(ScoreOf("aab", "ab"), ScoreOf("ab", "ab"), "A repeated letter should cost something.");
	}

	[TestMethod]
	public void Score_ManyRepeatedLetters_ScoreBelowOneTrailingLetter()
	{
		Assert.IsGreaterThan(ScoreOf("aaaaaaaaaab", "ab"), ScoreOf("abx", "ab"), "Nine repeated letters should cost more than one trailing letter.");
	}

	[TestMethod]
	[DataRow("EditItemManager", "EditItxmManager", "em")]
	[DataRow("axaB", "axxB", "ab")]
	[DataRow("Baxab", "Baxxb", "bab")]
	public void Score_LosingRematch_DoesNotGrantNextLetterAdjacency(string withLosingRematch, string withoutRematch, string pattern)
	{
		// A copy of the matched letter that loses the rematch is charged as skipped, so it must also count as
		// skipped for the next codepoint: no adjacency bonus, and no run that blocks a better-placed copy (#130).
		Assert.AreEqual(ScoreOf(withoutRematch, pattern), ScoreOf(withLosingRematch, pattern), $"'{withLosingRematch}' should score like '{withoutRematch}'.");
	}

	[TestMethod]
	public void Score_LosingRematch_DoesNotRaiseScore()
	{
		Assert.IsLessThanOrEqualTo(ScoreOf("axB", "ab"), ScoreOf("axaB", "ab"), "An extra unmatched copy of the first letter should not raise the score.");
	}

	[TestMethod]
	public void Score_RepeatedLettersAfterSeparatorMatch_AreCharged()
	{
		Assert.IsGreaterThan(ScoreOf("a_bbbbbbbbbb", "ab"), ScoreOf("a_b", "ab"), "Repeated letters after a separator match should cost something.");
	}

	[TestMethod]
	[DataRow("item", "itemMap")]
	[DataRow("list", "listTools")]
	[DataRow("test", "testTest")]
	[DataRow("ab", "ab_b")]
	public void Score_ExactMatch_OutranksSameTextWithSuffix(string exact, string withSuffix)
	{
		Assert.IsGreaterThan(ScoreOf(withSuffix, exact), ScoreOf(exact, exact), $"'{exact}' should outrank '{withSuffix}' for pattern '{exact}'.");
	}

	[TestMethod]
	[DataRow("main", "MainWindowControllerFactory", "Domain")]
	[DataRow("main", "src/main_window_controller_impl.cs", "src/domain.cs")]
	[DataRow("list", "ListViewControllerFactoryProvider", "blacklist")]
	public void Score_LongNameStartingWithPattern_OutranksMidWordMatch(string pattern, string wordStart, string midWord)
	{
		// The tail after the last match is capped like the prefix, so its length cannot outweigh a word-start bonus (#121).
		Assert.IsGreaterThan(ScoreOf(midWord, pattern), ScoreOf(wordStart, pattern), $"'{wordStart}' should outrank '{midWord}' for pattern '{pattern}'.");
	}

	[TestMethod]
	public void Score_TrailingText_IsChargedNoMoreThanTheCap()
	{
		int exact = ScoreOf("main", "main");
		for (int suffixLength = 1; suffixLength <= 40; suffixLength++)
		{
			int score = ScoreOf("main" + new string('x', suffixLength), "main");
			Assert.AreEqual(exact + Math.Max(suffixLength * Fuzzy.unmatchedLetterPenalty, Fuzzy.maxSuffixPenalty), score,
				$"A suffix of {suffixLength} characters should cost one point each, up to the documented cap of {Fuzzy.maxSuffixPenalty}.");
		}
	}

	[TestMethod]
	public void Score_GapsBetweenMatches_StayUncapped()
	{
		Assert.IsGreaterThan(ScoreOf("m" + new string('x', 20) + "ain", "main"), ScoreOf("m" + new string('x', 10) + "ain", "main"),
			"A longer gap between matched letters should still cost more.");
	}

	[TestMethod]
	[DataRow("sp", "AddressSpace", "AddresSpace")]
	[DataRow("sel", "classSelector", "clasSelector")]
	[DataRow("se", "cross_section", "cros_section")]
	public void Score_DoubledLetterBeforeWordBoundary_DoesNotBlockBoundaryBonus(string pattern, string real, string misspelt)
	{
		// The real word has one more letter than the misspelling, so it may trail by that letter's penalty but no more.
		Assert.IsGreaterThanOrEqualTo(ScoreOf(misspelt, pattern) - 1, ScoreOf(real, pattern), $"'{real}' should score about as well as '{misspelt}' for pattern '{pattern}'.");
	}

	[TestMethod]
	public void Score_InsertingJunkBeforeABoundaryCopy_DoesNotRaiseTheScore()
	{
		Assert.IsGreaterThanOrEqualTo(ScoreOf("ba1aA", "a"), ScoreOf("baaA", "a"), "Inserting a junk character should not raise the score.");
	}

	#endregion

	#region Digit Boundary Tests

	// A capital after a digit starts a word, as one after a lowercase letter does (#123). The scores are the table
	// from the issue; before the fix they were -2, -3, 0, -1 and 3. Since #121 the text after the last match costs
	// at most maxSuffixPenalty, which raised the first four by the part of their tail beyond five characters.
	[TestMethod]
	[DataRow("Int32Converter", "ic", 11)]
	[DataRow("Vector3Distance", "vd", 9)]
	[DataRow("Utf8Encoding", "ue", 12)]
	[DataRow("Sha256Managed", "sm", 10)]
	[DataRow("Base64Url", "bu", 13)]
	public void CapitalAfterDigit_EarnsCamelCaseBonus(string subject, string pattern, int expected)
	{
		Assert.AreEqual(expected, ScoreOf(subject, pattern));
	}

	[TestMethod]
	[DataRow("Int32Converter", "IntConverter", "ic")]
	[DataRow("Vector3Distance", "VectorDistance", "vd")]
	[DataRow("Utf8Encoding", "UtfEncoding", "ue")]
	[DataRow("Sha256Managed", "ShaManaged", "sm")]
	public void CapitalAfterDigit_ScoresWithinTheDigitPenaltyOfTheSameNameWithoutDigits(string withDigits, string withoutDigits, string pattern)
	{
		// The digits are unmatched characters, so they still cost a little, but no longer the camelCase bonus.
		int difference = ScoreOf(withoutDigits, pattern) - ScoreOf(withDigits, pattern);
		Assert.IsTrue(difference is >= 0 and < Fuzzy.camelCaseMatchBonus, $"difference was {difference}");
	}

	// The last capital of an acronym starts a word when a lowercase letter follows it, as a capital after a lowercase
	// letter does (#102). Before the fix UIElement scored 3, XDocument 8, IOException 12, UIButton 4 and HTMLParser 2.
	[TestMethod]
	[DataRow("UIElement", "UiElement", "ue")]
	[DataRow("IOException", "IoException", "ioe")]
	[DataRow("UIButton", "UiButton", "ub")]
	[DataRow("HTMLParser", "HtmlParser", "hp")]
	public void CapitalEndingAnAcronym_ScoresLikeTheSameNameInPascalCase(string acronym, string pascalCase, string pattern)
	{
		Assert.AreEqual(ScoreOf(pascalCase, pattern), ScoreOf(acronym, pattern));
	}

	[TestMethod]
	public void CapitalEndingAnAcronym_OutranksAMatchInsideAWord()
	{
		Assert.IsGreaterThan(ScoreOf("Xsd", "xd"), ScoreOf("XDocument", "xd"));
		Assert.IsGreaterThan(ScoreOf("Unique", "ue"), ScoreOf("UIElement", "ue"));
	}

	[TestMethod]
	[DataRow("HTML", "tm", 3)]
	[DataRow("IFoo", "f", 7)]
	[DataRow("ParseHTML", "h", 2)]
	[DataRow("UI\u0332Element", "ue", 14)]
	public void CapitalEndingAnAcronym_EarnsTheBonusOnlyBeforeALowercaseLetter(string subject, string pattern, int expected)
	{
		// Inside an all-caps run ("HTML") no capital is followed by a lowercase letter, so none starts a word. A combining
		// mark belongs to the letter before it, so it does not hide the lowercase letter after it.
		Assert.AreEqual(expected, ScoreOf(subject, pattern));
	}

	[TestMethod]
	[DataRow("UIElement", 2, true)]
	[DataRow("HTMLParser", 4, true)]
	[DataRow("HTML", 1, false)]
	[DataRow("HTML", 3, false)]
	[DataRow("Element", 0, false)]
	[DataRow("UiElement", 2, false)]
	public void IsAcronymWordStart_RequiresACapitalBetweenACapitalAndALowercaseLetter(string subject, int index, bool expected)
	{
		ArgumentNullException.ThrowIfNull(subject);
		bool isUpper = char.IsUpper(subject[index]);
		bool prevUpper = index > 0 && char.IsUpper(subject[index - 1]);
		Assert.AreEqual(expected, Fuzzy.IsAcronymWordStart(subject.AsSpan(), index, 1, isUpper, prevUpper));
	}

	// A supplementary-plane decimal digit such as U+1D7D1 MATHEMATICAL BOLD DIGIT THREE is a digit too, so the capital
	// after it starts a word just as after "3" or the basic-plane Arabic-Indic "\u0663" (#133).
	[TestMethod]
	[DataRow("Vector3Distance")]
	[DataRow("Vector\u0663Distance")]
	[DataRow("Vector\U0001D7D1Distance")]
	public void CapitalAfterAnyDecimalDigit_EarnsCamelCaseBonus(string subject)
	{
		Assert.AreEqual(9, ScoreOf(subject, "vd"));
	}

	[TestMethod]
	public void IsDecimalDigit_ClassifiesASupplementaryPlaneDigitAsAWhole()
	{
		string digit = "\U0001D7D1";
		Assert.IsTrue(Fuzzy.IsDecimalDigit(digit.AsSpan(), 0, 2));
		Assert.IsFalse(Fuzzy.IsDecimalDigit("\U00010400".AsSpan(), 0, 2), "A supplementary-plane letter is not a digit.");
	}

	[TestMethod]
	public void LowercaseAfterDigit_EarnsNoCamelCaseBonus()
	{
		Assert.AreEqual(ScoreOf("filexname", "fn"), ScoreOf("file2name", "fn"));
	}

	#endregion

	#region Letter Case Classification Tests

	// Letters whose other case is missing or longer than one character still count as lowercase or uppercase (#124),
	// so a capital after one earns the camelCase bonus like one after an ASCII letter. Before the fix the first
	// column scored 2, -2, 1 and -3.
	[TestMethod]
	[DataRow("MaßEinheit", "MasEinheit", "me")]
	[DataRow("aßC", "asC", "c")]
	[DataRow("kırmızıRenk", "kirmiziRenk", "kr")]
	[DataRow("xᴀBc", "xaBc", "b")]
	[DataRow("eﬀIcient", "efIcient", "i")]
	public void CapitalAfterLowercaseWithoutSimpleUppercase_ScoresLikeAsciiStandIn(string subject, string asciiStandIn, string pattern)
	{
		Assert.AreEqual(ScoreOf(asciiStandIn, pattern), ScoreOf(subject, pattern));
	}

	[TestMethod]
	[DataRow("ß", false, true)]
	[DataRow("ı", false, true)]
	[DataRow("ᴀ", false, true)]
	[DataRow("ﬀ", false, true)]
	[DataRow("ŉ", false, true)]
	[DataRow("ℝ", true, false)]
	[DataRow("ℂ", true, false)]
	[DataRow("ǅ", true, false)]
	[DataRow("Ⓐ", true, false)]
	[DataRow("ⓐ", false, true)]
	[DataRow("Ⅰ", true, false)]
	[DataRow("A", true, false)]
	[DataRow("a", false, true)]
	[DataRow("1", false, false)]
	[DataRow("_", false, false)]
	[DataRow("ª", false, false)]
	[DataRow("\U00010400", true, false)]
	[DataRow("\U00010428", false, true)]
	[DataRow("\U0001D400", true, false)]
	[DataRow("\U0001D41A", false, true)]
	public void GetLetterCase_ClassifiesByUnicodeCategoryAndCaseMapping(string value, bool expectedUpper, bool expectedLower)
	{
		ArgumentNullException.ThrowIfNull(value);

		Fuzzy.GetLetterCase(value, 0, value.Length, out bool isUpper, out bool isLower);

		Assert.AreEqual(expectedUpper, isUpper, $"isUpper for U+{char.ConvertToUtf32(value, 0):X4}");
		Assert.AreEqual(expectedLower, isLower, $"isLower for U+{char.ConvertToUtf32(value, 0):X4}");
	}

	#endregion

	#region Separator Tests

	[TestMethod]
	public void Score_PathSegmentMatch_OutranksMidWordMatch()
	{
		Assert.IsGreaterThan(ScoreOf("domain.cs", "main"), ScoreOf("src/main.cs", "main"), "A match starting a path segment should outrank one buried in a word.");
	}

	[TestMethod]
	public void Score_HyphenatedWordMatch_OutranksJoinedWordMatch()
	{
		Assert.IsGreaterThan(ScoreOf("getlist", "list"), ScoreOf("get-list", "list"), "A match after a hyphen should outrank one in the middle of a word.");
	}

	[TestMethod]
	[DataRow("src-main.cs")]
	[DataRow("src.main.cs")]
	[DataRow("src/main.cs")]
	[DataRow("src\\main.cs")]
	[DataRow("src\tmain.cs")]
	[DataRow("src main.cs")]
	public void Score_EverySeparator_EarnsTheSameBonusAsUnderscore(string subject)
	{
		Assert.AreEqual(ScoreOf("src_main.cs", "main"), ScoreOf(subject, "main"), $"'{subject}' should score like 'src_main.cs'.");
	}

	[TestMethod]
	[DataRow('_')]
	[DataRow('-')]
	[DataRow('.')]
	[DataRow('/')]
	[DataRow('\\')]
	[DataRow(' ')]
	[DataRow('\t')]
	[DataRow('\n')]
	public void IsSeparator_SeparatorCharacters_ReturnTrue(char value)
	{
		Assert.IsTrue(Fuzzy.IsSeparator(value));
	}

	[TestMethod]
	[DataRow('a')]
	[DataRow('Z')]
	[DataRow('0')]
	[DataRow(':')]
	public void IsSeparator_OtherCharacters_ReturnFalse(char value)
	{
		Assert.IsFalse(Fuzzy.IsSeparator(value));
	}

	#endregion

	#region Accent-Insensitive Tests

	[TestMethod]
	[DataRow("Caf\u00E9", "cafe", DisplayName = "Precomposed subject")]
	[DataRow("Cafe\u0301", "cafe", DisplayName = "Decomposed subject")]
	[DataRow("R\u00E9sum\u00E9", "resume", DisplayName = "Two accents")]
	[DataRow("Zo\u00EB", "zoe", DisplayName = "Diaeresis")]
	[DataRow("M\u00E1laga", "malaga", DisplayName = "Acute on a later letter")]
	[DataRow("Cafe", "caf\u00E9", DisplayName = "Accented pattern, plain subject")]
	[DataRow("\u00C9cole", "ecole", DisplayName = "Accented capital")]
	public void Contains_IgnoreAccents_MatchesPlainLetters(string subject, string pattern)
	{
		// Act
		bool result = Fuzzy.Contains(subject, pattern, FuzzyOptions.IgnoreAccents);
		bool scoredResult = Fuzzy.Contains(subject, pattern, FuzzyOptions.IgnoreAccents, out _);

		// Assert
		Assert.IsTrue(result, $"'{pattern}' should match '{subject}' when accents are ignored.");
		Assert.IsTrue(scoredResult, $"'{pattern}' should match '{subject}' when accents are ignored, with a score.");
	}

	[TestMethod]
	[DataRow("Caf\u00E9", "cafe", "Cafe")]
	[DataRow("Cafe\u0301", "cafe", "Cafe")]
	[DataRow("R\u00E9sum\u00E9Builder", "rb", "ResumeBuilder")]
	public void Contains_IgnoreAccents_ScoresLikeTheUnaccentedText(string subject, string pattern, string unaccented)
	{
		// Arrange
		Fuzzy.Contains(unaccented, pattern, out int expected);

		// Act
		Fuzzy.Contains(subject, pattern, FuzzyOptions.IgnoreAccents, out int actual);

		// Assert
		Assert.AreEqual(expected, actual, $"'{subject}' should score what '{unaccented}' scores once its accents are ignored.");
	}

	[TestMethod]
	[DataRow("Caf\u00E9", "cafe")]
	[DataRow("Cafe\u0301", "cafe")]
	[DataRow("Cafe", "caf\u00E9")]
	public void Contains_NoOptions_KeepsAccentsSignificant(string subject, string pattern)
	{
		// Act
		bool withNone = Fuzzy.Contains(subject, pattern, FuzzyOptions.None);
		bool withNoneScored = Fuzzy.Contains(subject, pattern, FuzzyOptions.None, out _);
		bool withDefault = Fuzzy.Contains(subject, pattern);

		// Assert
		Assert.IsFalse(withNone, "Without IgnoreAccents an accented letter should only match itself.");
		Assert.IsFalse(withNoneScored, "Without IgnoreAccents an accented letter should only match itself, with a score.");
		Assert.IsFalse(withDefault, "The default overload should keep accents significant.");
	}

	[TestMethod]
	[DataRow("Caf\u00E9 au lait", "cal")]
	[DataRow("FileSystemManager", "fsm")]
	[DataRow("\u00E9t\u00E9", "\u00E9t\u00E9")]
	[DataRow("hello", "xyz")]
	public void Contains_NoOptions_ScoresLikeTheDefaultOverload(string subject, string pattern)
	{
		// Arrange
		bool expectedResult = Fuzzy.Contains(subject, pattern, out int expectedScore);

		// Act
		bool actualResult = Fuzzy.Contains(subject, pattern, FuzzyOptions.None, out int actualScore);

		// Assert
		Assert.AreEqual(expectedResult, actualResult, "FuzzyOptions.None should match exactly as the default overload does.");
		Assert.AreEqual(expectedScore, actualScore, "FuzzyOptions.None should score exactly as the default overload does.");
	}

	[TestMethod]
	public void Contains_IgnoreAccents_KeepsLettersThatHaveNoDecomposition()
	{
		// "\u00F8" (o with stroke) is a letter of its own, not "o" plus a combining mark, so it is not folded.
		Assert.IsFalse(Fuzzy.Contains("\u00F8l", "ol", FuzzyOptions.IgnoreAccents));
	}

	[TestMethod]
	public void Contains_IgnoreAccents_ToleratesALoneSurrogate()
	{
		// Act
		bool result = Fuzzy.Contains("\uD800Caf\u00E9", "cafe", FuzzyOptions.IgnoreAccents);

		// Assert
		Assert.IsTrue(result, "A lone surrogate should not stop the rest of the text from having its accents ignored.");
	}

	#endregion
}
