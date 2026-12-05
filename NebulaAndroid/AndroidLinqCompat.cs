namespace Nebula;

// .NET 10 で追加されたSystem.Linq.Enumerable.ShuffleがVirial.Helpers.EnumerableHelper.Shuffleの呼び出しを曖昧にする問題の対処
internal static class AndroidLinqCompat
{
    public static T[] Shuffle<T>(this IEnumerable<T> enumerable) => Virial.Helpers.EnumerableHelper.Shuffle(enumerable);
}
