using System.Collections.Generic;
using Bastion.Client.Theme;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Controls;

public sealed class StepDots : StackPanel
{
    private const float DotHeight = 12;
    private const float DotWidth = 12;
    private const float CurrentDotWidth = 30;
    private const float DotSpacing = 8;
    private const int RadiiPerHeight = 2;
    private const int FirstStepNumber = 1;

    private readonly List<RectangleRuntime> _dots = [];
    private int _currentStepNumber = FirstStepNumber;

    public StepDots(int stepCount)
    {
        Orientation = Orientation.Horizontal;
        Spacing = DotSpacing;
        for (int dotIndex = 0; dotIndex < stepCount; dotIndex++)
        {
            RectangleRuntime dot = CreateDot();
            _dots.Add(dot);
            var dotPanel = new Panel
            {
                WidthUnits = DimensionUnitType.RelativeToChildren,
                Height = DotHeight,
                HeightUnits = DimensionUnitType.Absolute,
            };
            dotPanel.Visual.Children.Add(dot);
            AddChild(dotPanel);
        }

        ShowProgress();
    }

    public int CurrentStepNumber
    {
        get => _currentStepNumber;
        set
        {
            _currentStepNumber = value;
            ShowProgress();
        }
    }

    private static RectangleRuntime CreateDot()
    {
        return new RectangleRuntime
        {
            CornerRadius = DotHeight / RadiiPerHeight,
            IsFilled = true,
            StrokeWidth = 0,
            Width = DotWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = DotHeight,
            HeightUnits = DimensionUnitType.Absolute,
            YOrigin = VerticalAlignment.Center,
            YUnits = GeneralUnitType.PixelsFromMiddle,
        };
    }

    private void ShowProgress()
    {
        for (int dotIndex = 0; dotIndex < _dots.Count; dotIndex++)
        {
            int stepNumber = dotIndex + FirstStepNumber;
            bool isCurrent = stepNumber == _currentStepNumber;
            RectangleRuntime dot = _dots[dotIndex];
            dot.Width = isCurrent ? CurrentDotWidth : DotWidth;
            dot.FillColor = PickDotColor(stepNumber, isCurrent);
        }
    }

    private Color PickDotColor(int stepNumber, bool isCurrent)
    {
        if (isCurrent)
        {
            return Palette.IdentityAccent;
        }

        return stepNumber < _currentStepNumber ? Palette.Accent : Palette.BorderStrong;
    }
}
