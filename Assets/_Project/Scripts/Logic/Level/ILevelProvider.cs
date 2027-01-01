namespace HopOn.Logic
{
    public interface ILevelProvider
    {
        int Count { get; }

        Level Get(int index);

        int IndexOf(string levelId);

        string IdAt(int index);
    }
}
