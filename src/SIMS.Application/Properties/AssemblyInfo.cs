using System.Runtime.CompilerServices;

// Allow the existing SIMS.Tests project to exercise legacy constructors
// without exposing those constructors to production assemblies.
[assembly: InternalsVisibleTo("SIMS.Tests")]