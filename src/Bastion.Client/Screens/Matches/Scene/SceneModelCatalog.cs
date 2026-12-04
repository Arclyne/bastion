using System;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Screens.Matches.Scene;

public sealed class SceneModelCatalog
{
    private const string ClassicBoardAssetName = "Models/tablero_clasico_9x9";
    private const string QuickBoardAssetName = "Models/tablero_clasico_7x7";
    private const string PawnAssetName = "Models/peon_clasico";

    public SceneModelCatalog(ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(content);

        ClassicBoard = Load(content, ClassicBoardAssetName);
        QuickBoard = Load(content, QuickBoardAssetName);
        Pawn = Load(content, PawnAssetName);
    }

    public SceneModel ClassicBoard { get; }

    public SceneModel QuickBoard { get; }

    public SceneModel Pawn { get; }

    private static SceneModel Load(ContentManager content, string assetName)
    {
        Model model = content.Load<Model>(assetName);
        return new SceneModel(model);
    }
}
