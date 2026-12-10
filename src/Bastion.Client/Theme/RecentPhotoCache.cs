using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Bastion.Domain.Common;

namespace Bastion.Client.Theme;

public sealed class RecentPhotoCache<TPhoto>
    where TPhoto : class, IDisposable
{
    private readonly int _capacity;
    private readonly Func<byte[], Lookup<TPhoto>> _decodePhoto;
    private readonly Dictionary<string, LinkedListNode<CachedPhoto>> _photosByKey = [];
    private readonly LinkedList<CachedPhoto> _photosByLastUse = [];

    public RecentPhotoCache(int capacity, Func<byte[], Lookup<TPhoto>> decodePhoto)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentNullException.ThrowIfNull(decodePhoto);

        _capacity = capacity;
        _decodePhoto = decodePhoto;
    }

    public Lookup<TPhoto> GetPhoto(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);

        string key = Convert.ToHexString(SHA256.HashData(png));
        if (_photosByKey.TryGetValue(key, out LinkedListNode<CachedPhoto>? cachedNode))
        {
            _photosByLastUse.Remove(cachedNode);
            _photosByLastUse.AddFirst(cachedNode);
            return Lookup.Found(cachedNode.Value.Photo);
        }

        Lookup<TPhoto> decodedPhoto = _decodePhoto(png);
        if (decodedPhoto.IsFound)
        {
            Keep(key, decodedPhoto.GetValue());
        }

        return decodedPhoto;
    }

    private void Keep(string key, TPhoto photo)
    {
        if (_photosByKey.Count == _capacity)
        {
            DropLeastRecentPhoto();
        }

        LinkedListNode<CachedPhoto> node = _photosByLastUse.AddFirst(new CachedPhoto(key, photo));
        _photosByKey[key] = node;
    }

    private void DropLeastRecentPhoto()
    {
        LinkedListNode<CachedPhoto> leastRecentNode = _photosByLastUse.Last!;
        _photosByLastUse.RemoveLast();
        _photosByKey.Remove(leastRecentNode.Value.Key);
        leastRecentNode.Value.Photo.Dispose();
    }

    private sealed record CachedPhoto(string Key, TPhoto Photo);
}
