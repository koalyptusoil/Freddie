using Freddie.Dsp;

namespace Freddie.App;

sealed record LivePatch(string Name, Settings Sound, string? IR);
