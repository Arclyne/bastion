using System;
using System.Collections.Generic;
using Bastion.Client.Theme;
using Bastion.Domain.Common;
using Xunit;

namespace Bastion.Client.Tests.Theme;

public sealed class TestRecentPhotoCache
{
    private const int TwoPhotos = 2;

    private static readonly byte[] _firstPng = [1];
    private static readonly byte[] _secondPng = [2];
    private static readonly byte[] _thirdPng = [3];

    private readonly List<FakePhoto> _decodedPhotos = [];

    [Fact]
    public void GetPhoto_SamePhotoTwice_DecodesOnce()
    {
        RecentPhotoCache<FakePhoto> cache = CreateCache(TwoPhotos);

        FakePhoto firstPhoto = cache.GetPhoto(_firstPng).GetValue();
        FakePhoto secondPhoto = cache.GetPhoto([1]).GetValue();

        Assert.Equal((1, true), (_decodedPhotos.Count, ReferenceEquals(firstPhoto, secondPhoto)));
    }

    [Fact]
    public void GetPhoto_FullCache_DisposesLeastRecentPhoto()
    {
        RecentPhotoCache<FakePhoto> cache = CreateCache(TwoPhotos);
        FakePhoto firstPhoto = cache.GetPhoto(_firstPng).GetValue();
        FakePhoto secondPhoto = cache.GetPhoto(_secondPng).GetValue();
        cache.GetPhoto(_firstPng);

        cache.GetPhoto(_thirdPng);

        Assert.Equal((false, true), (firstPhoto.IsDisposed, secondPhoto.IsDisposed));
    }

    [Fact]
    public void GetPhoto_UnreadablePhoto_DecodesAgainNextTime()
    {
        RecentPhotoCache<FakePhoto> cache = CreateCache(TwoPhotos, isReadable: false);

        cache.GetPhoto(_firstPng);
        Lookup<FakePhoto> secondLookup = cache.GetPhoto(_firstPng);

        Assert.Equal((2, false), (_decodedPhotos.Count, secondLookup.IsFound));
    }

    private RecentPhotoCache<FakePhoto> CreateCache(int capacity, bool isReadable = true)
    {
        return new RecentPhotoCache<FakePhoto>(capacity, png => Decode(isReadable));
    }

    private Lookup<FakePhoto> Decode(bool isReadable)
    {
        var photo = new FakePhoto();
        _decodedPhotos.Add(photo);
        return isReadable ? Lookup.Found(photo) : Lookup.Missing<FakePhoto>("unreadable");
    }

    private sealed class FakePhoto : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}
