/// A complete parser built from the operations: splitting text into words, as
/// TestNot in Tests/TestParser.cs does. It shows that the individual properties
/// are strong enough to prove something about a parser that uses them.
module Sprog.Words

open FStar.Seq
open Sprog.Parser

/// Skip(IsWhiteSpace).Take(Not(IsWhiteSpace), out word), successful if the word
/// isn't empty
let word (space: predicate) : condition buffer = fun b ->
  let (w, rest) = take_while (not_ space) (skip_while space b) in
  (length w > 0, w, rest)

/// The condition consumes input whenever it succeeds, so TakeMany terminates
let word_well_behaved (space: predicate)
  : Lemma (well_behaved (word space))
  = introduce forall (b: buffer).
      (let (ok, _, rest) = word space b in is_suffix rest b /\ (ok ==> length rest < length b))
    with is_suffix_trans (snd (take_while (not_ space) (skip_while space b)))
                         (skip_while space b) b

let words (space: predicate) (b: buffer) : list buffer & buffer =
  word_well_behaved space;
  take_many (word space) b

/// [b] without its whitespace
let rec without_space (space: predicate) (b: buffer) : Tot buffer (decreases length b) =
  if length b = 0 then empty
  else if space (head b) then without_space space (tail b)
  else cons (head b) (without_space space (tail b))

let rec concat (ws: list buffer) : buffer =
  match ws with
  | [] -> empty
  | w :: rest -> append w (concat rest)

let is_word (space: predicate) (w: buffer) : prop =
  length w > 0 /\ (forall (j: nat). j < length w ==> not (space (index w j)))

let rec all_words (space: predicate) (ws: list buffer) : prop =
  match ws with
  | [] -> True
  | w :: rest -> is_word space w /\ all_words space rest

let rec without_space_skip (space: predicate) (b: buffer) (n: nat{n <= length b})
  : Lemma (requires forall (j: nat). j < n ==> space (index b j))
          (ensures without_space space b == without_space space (slice b n (length b)))
          (decreases n)
  = if n = 0 then lemma_eq_intro b (slice b 0 (length b))
    else begin
      without_space_skip space (tail b) (n - 1);
      lemma_eq_intro (slice (tail b) (n - 1) (length b - 1)) (slice b n (length b))
    end

let rec without_space_take (space: predicate) (b: buffer) (n: nat{n <= length b})
  : Lemma (requires forall (j: nat). j < n ==> not (space (index b j)))
          (ensures without_space space b ==
                   append (slice b 0 n) (without_space space (slice b n (length b))))
          (decreases n)
  = if n = 0 then begin
      lemma_eq_intro b (slice b 0 (length b));
      lemma_eq_intro (without_space space b) (append (slice b 0 0) (without_space space b))
    end
    else begin
      let later = without_space space (slice b n (length b)) in
      without_space_take space (tail b) (n - 1);
      lemma_eq_intro (slice (tail b) (n - 1) (length b - 1)) (slice b n (length b));
      lemma_eq_intro (cons (head b) (append (slice (tail b) 0 (n - 1)) later))
                     (append (slice b 0 n) later)
    end

let rec collected_words (space: predicate) (b: buffer) (ws: list buffer) (rest: buffer)
  : Lemma (requires collects (word space) b ws rest)
          (ensures length rest == 0 /\ all_words space ws /\ concat ws == without_space space b)
          (decreases ws)
  = let start = skip_while space b in
    let (w, next) = take_while (not_ space) start in
    without_space_skip space b (length b - length start);
    without_space_take space start (length w);
    lemma_eq_intro w (slice start 0 (length w));
    match ws with
    | [] -> lemma_eq_intro (without_space space b) empty
    | _ :: later -> collected_words space next later rest

/// The parser reads all of the input. Every word is non-empty and has no
/// whitespace, and together the words are the input without its whitespace.
let words_correct (space: predicate) (b: buffer)
  : Lemma (let (ws, rest) = words space b in
           length rest == 0 /\ all_words space ws /\ concat ws == without_space space b)
  = word_well_behaved space;
    let (ws, rest) = words space b in
    collected_words space b ws rest
