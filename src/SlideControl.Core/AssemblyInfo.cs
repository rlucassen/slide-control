using System.Runtime.CompilerServices;

// Lets SlideControl.Tests exercise the internal digest-auth parsing/building logic
// directly rather than only indirectly through HTTP round trips.
[assembly: InternalsVisibleTo("SlideControl.Tests")]
