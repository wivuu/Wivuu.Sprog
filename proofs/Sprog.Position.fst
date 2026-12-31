/// Model of ParserError.CalculateLineAndCol in Sprog/ParserError.cs, compared
/// with the usual definition of a line and column.
module Sprog.Position

open FStar.Seq
open Sprog.Parser

let newline : char = 10us
let not_newline : predicate = fun c -> c <> newline

(*** Specification *)

/// Number of newlines in the first [i] characters
let rec newlines (t: buffer) (i: nat{i <= length t}) : nat =
  if i = 0 then 0
  else newlines t (i - 1) + (if index t (i - 1) = newline then 1 else 0)

/// Index at which the line containing offset [i] starts
let rec line_start (t: buffer) (i: nat{i <= length t}) : n: nat{n <= i} =
  if i = 0 || index t (i - 1) = newline then i else line_start t (i - 1)

/// One-based line and column of offset [i]
let position (t: buffer) (i: nat{i <= length t}) : int & int =
  (1 + newlines t i, 1 + i - line_start t i)

/// [p1] comes before [p2] in the text
let before (p1 p2: int & int) : bool =
  fst p1 < fst p2 || (fst p1 = fst p2 && snd p1 < snd p2)

/// Positions increase with the offset, so no two offsets share a position
let rec position_increasing (t: buffer) (i: nat) (j: nat{i < j /\ j <= length t})
  : Lemma (ensures before (position t i) (position t j)) (decreases j)
  = if i < j - 1 then position_increasing t i (j - 1)

(*** Implementation *)

/// The for loop. [prev] is `prevline`. [remaining] can be any integer, because
/// ParserError has a public constructor that doesn't check it.
let rec calculate_loop (t: buffer) (remaining: int)
                       (prev: buffer{length prev <= length t}) (line: int)
  : Tot (int & int) (decreases length prev)
  = let line_end = skip_while not_newline prev in
    let next = skip_one line_end in
    if length line_end = 0 || length next < remaining then
      let index = length t - remaining in
      let line_start = length t - length prev in
      (line, 1 + index - line_start)
    else calculate_loop t remaining next (line + 1)

let calculate_line_and_col (t: buffer) (remaining: int)
  : int & int
  = calculate_loop t remaining t 1

(*** Proofs *)

/// Without a newline in between, two offsets are on the same line
let rec same_line (t: buffer) (s: nat) (i: nat{s <= i /\ i <= length t})
  : Lemma
    (requires line_start t s == s /\
              (forall (j: nat). s <= j /\ j < i ==> index t j <> newline))
    (ensures newlines t i == newlines t s /\ line_start t i == s)
    (decreases i)
  = if i > s then same_line t s (i - 1)

/// Loop invariant: [prev] starts at offset [s], which begins a line, and the
/// error offset [i] is not before it
let rec calculate_loop_correct (t: buffer) (i: nat{i <= length t}) (s: nat{s <= i})
  : Lemma
    (requires line_start t s == s)
    (ensures calculate_loop t (length t - i) (slice t s (length t)) (1 + newlines t s)
             == position t i)
    (decreases length t - s)
  = let prev = slice t s (length t) in
    let line_end = skip_while not_newline prev in
    let next = skip_one line_end in
    let stop = length t - length line_end in
    let e = length t - length next in
    assert (forall (j: nat). s <= j /\ j < stop ==> index t j == index prev (j - s));
    same_line t s stop;
    if length line_end = 0 || i < e then same_line t s i
    else begin
      lemma_eq_intro next (slice t e (length t));
      assert (index t stop == index line_end 0);
      assert (e == stop + 1 /\ newlines t e == newlines t s + 1);
      calculate_loop_correct t i e;
      assert (calculate_loop t (length t - i) prev (1 + newlines t s) ==
              calculate_loop t (length t - i) next (1 + newlines t s + 1))
    end

/// CalculateLineAndCol returns the true position of every offset in every text
let calculate_correct (t: buffer) (i: nat{i <= length t})
  : Lemma (calculate_line_and_col t (length t - i) == position t i)
  = lemma_eq_intro t (slice t 0 (length t));
    calculate_loop_correct t i 0

/// An error raised by a parser over part of [t] is reported where that parser
/// starts. Every operation returns a suffix of its input, so this covers any
/// parser derived from `new Parser(t)`.
let failure_position (t b: buffer)
  : Lemma (requires is_suffix b t)
          (ensures (let Throws remaining = fail b in
                    remaining <= length t /\
                    calculate_line_and_col t remaining == position t (length t - length b)))
  = calculate_correct t (length t - length b)

(*** Invalid values of Remaining *)

/// More characters remaining than the text has, for example because it isn't the
/// text that was parsed: line 1, with a column that is zero or negative
let calculate_too_many_remaining (t: buffer) (remaining: int)
  : Lemma (requires remaining > length t)
          (ensures calculate_line_and_col t remaining == (1, 1 - (remaining - length t)))
  = ()

let rec calculate_loop_negative (t: buffer) (remaining: int)
                                (prev: buffer{length prev <= length t}) (line: int)
  : Lemma (requires remaining < 0)
          (ensures (let (l, c) = calculate_loop t 0 prev line in
                    calculate_loop t remaining prev line == (l, c - remaining)))
          (decreases length prev)
  = let line_end = skip_while not_newline prev in
    if length line_end > 0 then calculate_loop_negative t remaining (skip_one line_end) (line + 1)

/// A negative number remaining: the last line, that far past its end
let calculate_negative_remaining (t: buffer) (remaining: int)
  : Lemma (requires remaining < 0)
          (ensures (let (line, col) = position t (length t) in
                    calculate_line_and_col t remaining == (line, col - remaining)))
  = calculate_loop_negative t remaining t 1;
    calculate_correct t (length t)
