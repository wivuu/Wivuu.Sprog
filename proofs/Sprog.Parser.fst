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

/// MatchWhile(Predicate, int). The C# parameter is signed: a negative [take]
/// matches nothing.
let match_while_take (p: predicate) (b: buffer) (take: int)
  : Pure nat (requires True)
    (ensures fun n -> is_longest_match p b (if take < 0 then 0 else take) n)
  = let len = if length b <= take then length b else take in
    if len < 0 then 0 else match_while_loop p b len 0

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

(*** Peek *)

/// Peek(int, out ReadOnlySpan<char>) and Peek(int, out string?). `None` is the
/// C# `default`. A negative length throws in C#, so it is excluded here.
let peek (n: nat) (b: buffer)
  : Pure (option buffer) (requires True)
    (ensures fun r ->
      match r with
      | None -> length b < n
      | Some m -> n <= length b /\ length m == n /\ b `equal` append m (slice b n (length b)))
  = if length b < n then None else Some (slice b 0 n)

(*** StartsWith *)

/// StartsWith(ReadOnlySpan<char>), i.e. MemoryExtensions.StartsWith
let starts_with (v b: buffer) : prop =
  length v <= length b /\ slice b 0 (length v) == v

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
  = skip_while (fun x -> x <> c) b

/// The comparison loop of Skip(ReadOnlySpan<char>). `None` is the early return.
let rec skip_span_loop (v: buffer) (b: buffer{length v <= length b}) (i: nat{i <= length v})
  : Pure (option nat)
    (requires forall (j: nat). j < i ==> index b j == index v j)
    (ensures fun r ->
      match r with
      | Some n -> n == length v /\ (forall (j: nat). j < length v ==> index b j == index v j)
      | None -> exists (j: nat). j < length v /\ index b j =!= index v j)
    (decreases length v - i)
  = if i < length v
    then (if index b i <> index v i then None else skip_span_loop v b (i + 1))
    else Some i

/// Skip(ReadOnlySpan<char>): all or nothing. Either all of [v] is consumed, or
/// the input did not start with [v] and is returned untouched.
let skip_span (v b: buffer)
  : Pure buffer (requires True)
    (ensures fun rest ->
      is_suffix rest b /\
      (starts_with v b ==> b == append v rest) /\
      (~(starts_with v b) ==> rest == b))
  = if length b < length v then b
    else match skip_span_loop v b 0 with
      | None ->
        introduce starts_with v b ==> False
        with assert (forall (j: nat). j < length v ==> index (slice b 0 (length v)) j == index b j);
        b
      | Some i ->
        lemma_eq_intro (slice b 0 (length v)) v;
        lemma_eq_intro b (append v (slice b i (length b)));
        slice b i (length b)

/// Skipping a literal undoes prepending it
let skip_span_append (v rest: buffer)
  : Lemma (skip_span v (append v rest) == rest)
  = lemma_eq_intro (slice (append v rest) 0 (length v)) v;
    lemma_append_inj v (skip_span v (append v rest)) v rest

(*** Not, Or *)

let not_ (p: predicate) : predicate = fun c -> not (p c)
let or_ (p q: predicate) : predicate = fun c -> p c || q c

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

/// TakeMany terminates for well-behaved conditions, collects at most one item
/// per input character, and returns a suffix of the input. As in the C#, input
/// consumed by the final, failing call is not given back.
let rec take_many (#a: Type) (f: condition a) (b: buffer)
  : Pure (list a & buffer)
    (requires well_behaved f)
    (ensures fun (items, rest) ->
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
