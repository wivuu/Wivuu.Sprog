/// Model of Sprog/Parser.cs, Sprog/Parser.Operations.cs and
/// Sprog/ParserUtilities.cs, with proofs about each operation.
///
/// A Parser is modelled by the contents of its Buffer. Seq.index and Seq.slice
/// demand in-bounds arguments, so a definition being accepted here also means
/// the corresponding C# indexing and slicing stays in bounds.
module Sprog.Parser

open FStar.Seq

/// A UTF-16 code unit
type char = FStar.UInt16.t
type buffer = seq char
type predicate = char -> bool

/// `default(char)`
let nul : char = 0us

(*** Vocabulary *)

/// [rest] is what remains of [b] after consuming some prefix of it
let is_suffix (rest b: buffer) : prop =
  length rest <= length b /\
  rest == slice b (length b - length rest) (length b)

let is_suffix_trans (a b c: buffer)
  : Lemma (requires is_suffix a b /\ is_suffix b c) (ensures is_suffix a c)
  = lemma_eq_intro a (slice c (length c - length a) (length c))

/// [n] is the length of the longest prefix of [b], up to [limit] characters,
/// in which every character satisfies [p]
let is_longest_match (p: predicate) (b: buffer) (limit n: nat) : prop =
  n <= length b /\ n <= limit /\
  (forall (j: nat). j < n ==> p (index b j)) /\
  (n < length b /\ n < limit ==> not (p (index b n)))

/// The specification has only one solution, so it fully determines the result
let longest_match_unique (p: predicate) (b: buffer) (limit n m: nat)
  : Lemma (requires is_longest_match p b limit n /\ is_longest_match p b limit m)
          (ensures n == m)
  = ()

(*** Not, Or *)

let not_ (p: predicate) : predicate = fun c -> not (p c)
let or_ (p q: predicate) : predicate = fun c -> p c || q c

(*** MatchWhile *)

let rec match_while_loop (p: predicate) (b: buffer) (len: nat{len <= length b}) (i: nat{i <= len})
  : Pure nat
    (requires forall (j: nat). j < i ==> p (index b j))
    (ensures fun n -> is_longest_match p b len n)
    (decreases len - i)
  = if i < len && p (index b i) then match_while_loop p b len (i + 1) else i

/// MatchWhile(Predicate)
let match_while (p: predicate) (b: buffer)
  : Pure nat (requires True) (ensures fun n -> is_longest_match p b (length b) n)
  = match_while_loop p b (length b) 0

/// A predicate that may read and change state, such as a captured variable
type stateful_predicate (st: Type) = st -> char -> bool & st

/// The state after calling [p] once on each of the first [n] characters, in order
let rec state_after (#st: Type) (p: stateful_predicate st) (s: st) (b: buffer)
                    (n: nat{n <= length b})
  : st
  = if n = 0 then s else snd (p (state_after p s b (n - 1)) (index b (n - 1)))

/// MatchWhile(Predicate) again, for predicates with state. It calls the predicate
/// once per character, in order, stopping after the first one that fails.
let rec match_while_stateful (#st: Type) (p: stateful_predicate st) (s0: st) (b: buffer)
                             (i: nat{i <= length b}) (s: st)
  : Pure (nat & st)
    (requires s == state_after p s0 b i /\
              (forall (j: nat). j < i ==> fst (p (state_after p s0 b j) (index b j))))
    (ensures fun (n, s') ->
      n <= length b /\
      (forall (j: nat). j < n ==> fst (p (state_after p s0 b j) (index b j))) /\
      (n < length b ==> not (fst (p (state_after p s0 b n) (index b n)))) /\
      s' == state_after p s0 b (if n < length b then n + 1 else n))
    (decreases length b - i)
  = if i < length b then begin
      let (ok, s') = p s (index b i) in
      if ok then match_while_stateful p s0 b (i + 1) s' else (i, s')
    end
    else (i, s)

(*** MatchUntil *)

/// The predicate that stands for a single character
let equal_to (c: char) : predicate = fun x -> x = c

/// MemoryExtensions.IndexOf and IndexOfAny, as documented: the index of the first
/// character that satisfies [p], or -1
let rec index_of (p: predicate) (b: buffer) (i: nat{i <= length b})
  : Pure int
    (requires forall (j: nat). j < i ==> not (p (index b j)))
    (ensures fun r ->
      if r < 0
      then r == -1 /\ (forall (j: nat). j < length b ==> not (p (index b j)))
      else r < length b /\ p (index b r) /\ (forall (j: nat). j < r ==> not (p (index b j))))
    (decreases length b - i)
  = if i >= length b then -1
    else if p (index b i) then i
    else index_of p b (i + 1)

/// MatchUntil(char) is the case p = equal_to value. In MatchUntil(SearchValues<char>),
/// [p] is membership of the set. Finds what MatchWhile(Not(p)) would.
let match_until (p: predicate) (b: buffer)
  : Pure nat (requires True)
    (ensures fun n ->
      is_longest_match (not_ p) b (length b) n /\ n == match_while (not_ p) b)
  = let i = index_of p b 0 in
    let n: nat = if i < 0 then length b else i in
    longest_match_unique (not_ p) b (length b) n (match_while (not_ p) b);
    n

/// MatchWhile(SearchValues<char>), where [p] is membership of the set.
/// MemoryExtensions.IndexOfAnyExcept is IndexOfAny for the opposite set.
let match_while_in (p: predicate) (b: buffer)
  : Pure nat (requires True) (ensures fun n -> n == match_while p b)
  = let i = index_of (not_ p) b 0 in
    let n: nat = if i < 0 then length b else i in
    longest_match_unique p b (length b) n (match_while p b);
    n

(*** Take *)

/// Take(out char)
let take_one (b: buffer)
  : Pure (char & buffer) (requires True)
    (ensures fun (c, rest) ->
      is_suffix rest b /\
      (length b > 0 ==> b `equal` cons c rest) /\
      (length b == 0 ==> c == nul /\ rest == b))
  = if length b > 0 then (index b 0, slice b 1 (length b)) else (nul, b)

/// Take(Predicate, out char)
let take_if (p: predicate) (b: buffer)
  : Pure (char & buffer) (requires True)
    (ensures fun (c, rest) ->
      is_suffix rest b /\
      (if length b > 0 && p (index b 0)
       then b `equal` cons c rest
       else c == nul /\ rest == b))
  = if length b > 0 && p (index b 0) then (index b 0, slice b 1 (length b)) else (nul, b)

/// Take(Predicate, out ReadOnlySpan<char>) and Take(Predicate, out string):
/// nothing is lost or reordered, and the match is as long as possible
let take_while (p: predicate) (b: buffer)
  : Pure (buffer & buffer) (requires True)
    (ensures fun (m, rest) ->
      is_suffix rest b /\
      b `equal` append m rest /\
      is_longest_match p b (length b) (length m))
  = let i = match_while p b in
    (slice b 0 i, slice b i (length b))

/// Take(SearchValues<char>, ...), returning a span or a string: the same as
/// Take(p), where [p] is membership of the set
let take_while_in (p: predicate) (b: buffer)
  : Pure (buffer & buffer) (requires True) (ensures fun r -> r == take_while p b)
  = let i = match_while_in p b in
    (slice b 0 i, slice b i (length b))

/// TakeUntil, for a character or a set of them, returning a span or a string: the
/// same as Take(Not(p)), so nothing is lost and the match has no stop character
let take_until (p: predicate) (b: buffer)
  : Pure (buffer & buffer) (requires True)
    (ensures fun (m, rest) ->
      (m, rest) == take_while (not_ p) b /\
      (forall (j: nat). j < length m ==> not (p (index m j))) /\
      (length rest > 0 ==> p (index rest 0)))
  = let i = match_until p b in
    (slice b 0 i, slice b i (length b))

(*** Peek *)

type peeked =
  | Default
  | Match: buffer -> peeked
  | OutOfRange // ArgumentOutOfRangeException, from slicing

/// Peek(int, out ReadOnlySpan<char>) and Peek(int, out string?): throws only for
/// a negative length
let peek (n: int) (b: buffer)
  : Pure peeked (requires True)
    (ensures fun r ->
      match r with
      | OutOfRange -> n < 0
      | Default -> length b < n
      | Match m -> 0 <= n /\ n <= length b /\ length m == n /\
                   b `equal` append m (slice b n (length b)))
  = if length b < n then Default
    else if n < 0 then OutOfRange
    else Match (slice b 0 n)

/// Peek(out char)
let peek_one (b: buffer)
  : Pure char (requires True) (ensures fun c -> c == fst (take_one b))
  = if length b = 0 then nul else index b 0

(*** Tests *)

/// IsEOF()
let is_eof (b: buffer)
  : Pure bool (requires True) (ensures fun r -> r <==> b `equal` empty)
  = length b = 0

/// The meaning of StartsWith(ReadOnlySpan<char>)
let starts_with (v b: buffer) : prop =
  length v <= length b /\ slice b 0 (length v) == v

/// StartsWith(ReadOnlySpan<char>), i.e. MemoryExtensions.StartsWith
let starts_with_span (v b: buffer)
  : Pure bool (requires True)
    (ensures fun r ->
      (r <==> starts_with v b) /\
      (r <==> (exists (rest: buffer). b == append v rest)))
  = let r = length v <= length b && eq (slice b 0 (length v)) v in
    introduce starts_with v b ==> (exists (rest: buffer). b == append v rest)
    with lemma_split b (length v);
    introduce forall (rest: buffer). b == append v rest ==> starts_with v b
    with introduce _ ==> _
    with lemma_eq_intro (slice (append v rest) 0 (length v)) v;
    r

/// StartsWith(Predicate). StartsWith(char) is the case p = (fun c -> c = value).
let starts_with_if (p: predicate) (b: buffer)
  : Pure bool (requires True)
    (ensures fun r -> r <==> (exists (c: char) (rest: buffer). p c /\ b == cons c rest))
  = let r = length b > 0 && p (index b 0) in
    introduce r == true ==> (exists (c: char) (rest: buffer). p c /\ b == cons c rest)
    with begin
      lemma_eq_intro b (cons (index b 0) (slice b 1 (length b)));
      assert (p (index b 0) /\ b == cons (index b 0) (slice b 1 (length b)))
    end;
    r

(*** Skip *)

/// SkipOne()
let skip_one (b: buffer)
  : Pure buffer (requires True)
    (ensures fun rest ->
      is_suffix rest b /\
      length rest == (if length b > 0 then length b - 1 else 0))
  = if length b > 0 then slice b 1 (length b) else b

/// SkipOne(Predicate). SkipOne(char) is the case p = (fun c -> c = value).
let skip_one_if (p: predicate) (b: buffer)
  : Pure buffer (requires True) (ensures fun rest -> rest == snd (take_if p b))
  = if length b > 0 && p (index b 0) then slice b 1 (length b) else b

/// Skip(Predicate)
let skip_while (p: predicate) (b: buffer)
  : Pure buffer (requires True)
    (ensures fun rest ->
      is_suffix rest b /\
      rest == snd (take_while p b) /\
      (length rest > 0 ==> not (p (index rest 0))))
  = slice b (match_while p b) (length b)

/// If the first character is skipped, the rest is skipped as if it came first
let skip_while_step (p: predicate) (b: buffer)
  : Lemma (requires length b > 0 /\ p (index b 0))
          (ensures skip_while p b == skip_while p (slice b 1 (length b)))
  = let t = slice b 1 (length b) in
    let n = match_while p t in
    assert (forall (j: nat). 0 < j /\ j < length b ==> index b j == index t (j - 1));
    longest_match_unique p b (length b) (n + 1) (match_while p b);
    lemma_eq_intro (slice t n (length t)) (slice b (n + 1) (length b))

/// Skip(SearchValues<char>), where [p] is membership of the set
let skip_while_in (p: predicate) (b: buffer)
  : Pure buffer (requires True) (ensures fun rest -> rest == skip_while p b)
  = slice b (match_while_in p b) (length b)

/// char.IsWhiteSpace. Tests/TestModel.cs compares this for every char.
let is_white_space : predicate = fun c ->
  let open FStar.UInt16 in
  (gte c 0x09us && lte c 0x0Dus) || c = 0x20us || c = 0x85us || c = 0xA0us ||
  c = 0x1680us || (gte c 0x2000us && lte c 0x200Aus) || c = 0x2028us ||
  c = 0x2029us || c = 0x202Fus || c = 0x205Fus || c = 0x3000us

/// SkipWhiteSpace(). MemoryExtensions.TrimStart, as documented: removes leading
/// characters for as long as they are whitespace.
let rec skip_white_space (b: buffer)
  : Pure buffer (requires True)
    (ensures fun rest -> rest == skip_while is_white_space b)
    (decreases length b)
  = if length b > 0 && is_white_space (index b 0) then begin
      let rest = skip_white_space (slice b 1 (length b)) in
      skip_while_step is_white_space b;
      rest
    end
    else begin
      longest_match_unique is_white_space b (length b) 0 (match_while is_white_space b);
      lemma_eq_intro b (slice b 0 (length b));
      b
    end

/// Skipping twice is the same as skipping once
let skip_while_idempotent (p: predicate) (b: buffer)
  : Lemma (skip_while p (skip_while p b) == skip_while p b)
  = lemma_eq_intro (skip_while p (skip_while p b)) (skip_while p b)

/// SkipUntil(char): stops at the first occurrence of [c], or at the end of
/// input if there is none
let skip_until (c: char) (b: buffer)
  : Pure buffer (requires True)
    (ensures fun rest ->
      is_suffix rest b /\
      (forall (j: nat). j < length b - length rest ==> index b j <> c) /\
      (length rest > 0 ==> index rest 0 == c))
  = slice b (match_until (equal_to c) b) (length b)

/// SkipUntil(SearchValues<char>), where [p] is membership of the set
let skip_until_any (p: predicate) (b: buffer)
  : Pure buffer (requires True)
    (ensures fun rest ->
      is_suffix rest b /\
      rest == skip_while (not_ p) b /\
      rest == snd (take_until p b))
  = slice b (match_until p b) (length b)

/// SkipUntil(char) is the case of a set of one
let skip_until_one (c: char) (b: buffer)
  : Lemma (skip_until c b == skip_until_any (equal_to c) b)
  = ()

/// Skip(ReadOnlySpan<char>): all or nothing. Either all of [v] is consumed, or
/// the input did not start with [v] and is returned untouched.
let skip_span (v b: buffer)
  : Pure buffer (requires True)
    (ensures fun rest ->
      is_suffix rest b /\
      (starts_with v b ==> b == append v rest) /\
      (~(starts_with v b) ==> rest == b))
  = if starts_with_span v b then begin
      lemma_split b (length v);
      slice b (length v) (length b)
    end
    else b

/// Skipping a literal undoes prepending it
let skip_span_append (v rest: buffer)
  : Lemma (skip_span v (append v rest) == rest)
  = lemma_eq_intro (slice (append v rest) 0 (length v)) v;
    lemma_append_inj v (skip_span v (append v rest)) v rest

/// Skip(ReadOnlySpan<char>, out bool)
let skip_span_out (v b: buffer)
  : Pure (bool & buffer) (requires True)
    (ensures fun (skipped, rest) ->
      (skipped <==> starts_with v b) /\ rest == skip_span v b)
  = let skipped = starts_with_span v b in
    (skipped, (if skipped then skip_span v b else b))

/// Skip(char, out bool)
let skip_char_out (c: char) (b: buffer)
  : Pure (bool & buffer) (requires True)
    (ensures fun (skipped, rest) ->
      (if skipped then b `equal` cons c rest else rest == b) /\
      (skipped <==> length b > 0 /\ index b 0 == c))
  = let skipped = starts_with_if (fun x -> x = c) b in
    (skipped, (if skipped then skip_one b else b))

/// SkipIf(Predicate, out Parser)
let skip_if (p: predicate) (b: buffer)
  : Pure (bool & buffer) (requires True)
    (ensures fun (skipped, rest) ->
      skipped == starts_with_if p b /\ rest == skip_one_if p b)
  = if length b > 0 && p (index b 0) then (true, slice b 1 (length b)) else (false, b)

/// SkipIf(ReadOnlySpan<char>, out Parser) agrees with Skip(span, out bool)
let skip_if_span (v b: buffer)
  : Pure (bool & buffer) (requires True) (ensures fun r -> r == skip_span_out v b)
  = if starts_with_span v b then begin
      lemma_append_inj v (slice b (length v) (length b)) v (skip_span v b);
      (true, slice b (length v) (length b))
    end
    else (false, b)

/// Skipping a literal in two parts is the same as skipping it whole, if the
/// input starts with all of it
let skip_span_split (v w b: buffer)
  : Lemma (requires starts_with (append v w) b)
          (ensures skip_span w (skip_span v b) == skip_span (append v w) b)
  = let rest = skip_span (append v w) b in
    append_assoc v w rest;
    skip_span_append v (append w rest);
    skip_span_append w rest

(*** Skip with Not, Or *)

/// Skip(Not(p)) stops exactly where p first holds
let skip_not (p: predicate) (b: buffer)
  : Lemma (let rest = skip_while (not_ p) b in length rest > 0 ==> p (index rest 0))
  = ()

/// Skip(Or(p, q)) leaves nothing that either predicate would skip
let skip_or (p q: predicate) (b: buffer)
  : Lemma (let rest = skip_while (or_ p q) b in
           skip_while p rest == rest /\ skip_while q rest == rest)
  = let rest = skip_while (or_ p q) b in
    lemma_eq_intro (skip_while p rest) rest;
    lemma_eq_intro (skip_while q rest) rest

(*** TakeMany *)

/// A TakeManyCondition<T>: success flag, value, and the updated `ref` input
type condition (a: Type) = buffer -> bool & a & buffer

/// The condition only ever moves forward through the input, and makes progress
/// whenever it reports success. TakeMany does not check this; a condition that
/// succeeds without consuming anything makes the C# loop run forever.
let well_behaved (#a: Type) (f: condition a) : prop =
  forall (b: buffer).
    let (ok, _, rest) = f b in
    is_suffix rest b /\ (ok ==> length rest < length b)

/// [items] are the values of successive successful calls to [f], starting at [b],
/// and [rest] is the input left by the first call that fails
let rec collects (#a: Type) (f: condition a) (b: buffer) (items: list a) (rest: buffer)
  : Tot prop (decreases items)
  = let (ok, v, next) = f b in
    match items with
    | [] -> ok == false /\ rest == next
    | x :: xs -> ok == true /\ x == v /\ collects f next xs rest

/// TakeMany terminates for well-behaved conditions, collects every item in
/// order, and returns a suffix of the input. As in the C#, input consumed by the
/// final, failing call is not given back.
let rec take_many (#a: Type) (f: condition a) (b: buffer)
  : Pure (list a & buffer)
    (requires well_behaved f)
    (ensures fun (items, rest) ->
      collects f b items rest /\
      is_suffix rest b /\
      List.Tot.length items <= length b)
    (decreases length b)
  = let (ok, v, next) = f b in
    if ok then begin
      let (items, rest) = take_many f next in
      is_suffix_trans rest next b;
      (v :: items, rest)
    end
    else ([], next)

/// There is only one possible result
let rec collects_unique (#a: Type) (f: condition a) (b: buffer)
                        (items1 items2: list a) (rest1 rest2: buffer)
  : Lemma (requires collects f b items1 rest1 /\ collects f b items2 rest2)
          (ensures items1 == items2 /\ rest1 == rest2)
          (decreases items1)
  = match items1, items2 with
    | _ :: xs, _ :: ys -> let (_, _, next) = f b in collects_unique f next xs ys rest1 rest2
    | _ -> ()

/// Why [well_behaved] is needed: if the condition succeeds without consuming
/// anything, no finite list of items is a result, so the C# loops forever
let rec take_many_stuck (#a: Type) (f: condition a) (b: buffer) (items: list a) (rest: buffer)
  : Lemma (requires (let (ok, _, next) = f b in ok == true /\ next == b))
          (ensures ~(collects f b items rest))
          (decreases items)
  = match items with
    | [] -> ()
    | _ :: xs -> take_many_stuck f b xs rest

(*** Assert, Fail *)

/// What a call that may throw does. [Throws] carries ParserException.Remaining.
type outcome =
  | Continues: buffer -> outcome
  | Throws: remaining: nat -> outcome

/// Fail(string)
let fail (b: buffer) : outcome = Throws (length b)

/// Assert(bool, string)
let assert_that (assertion: bool) (b: buffer)
  : Pure outcome (requires True)
    (ensures fun r -> r == (if assertion then Continues b else fail b))
  = if not assertion then Throws (length b) else Continues b

/// Assert(ReadOnlySpan<char>): a non-empty message is the failure
let assert_message (message b: buffer)
  : Pure outcome (requires True)
    (ensures fun r -> r == assert_that (is_eof message) b)
  = if length message > 0 then Throws (length b) else Continues b
