global using Xunit;

// Lang.Dutch is global state: run the (fast) tests one after another so log texts stay English.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
