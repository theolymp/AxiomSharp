namespace AxiomSharp.AlgebraicStructures.Tests;

public class ElementOperatorTests
{
    [Fact]
    public void GroupElement_OperatorsDelegateToGroup()
    {
        var z12 = new CyclicGroup(12);
        var (a, b) = (z12.Element(7), z12.Element(8));
        Assert.Equal(3, (a * b).Value);                    // 15 mod 12
        Assert.Equal(5, (~a).Value);                       // 7 + 5 = 12
        Assert.Equal(9, (a ^ 3).Value);                    // 21 mod 12
        Assert.Equal(5, (a ^ -1).Value);
        Assert.Equal(a.Identity, a * ~a);
        Assert.Equal(12, z12.Element(1).OrderOfElement);
        Assert.Equal(4, z12.Element(3).OrderOfElement);    // 3, 6, 9, 0
        Assert.Throws<ArgumentException>(() => z12.Element(12));
        Assert.Throws<ArgumentException>(() => a * new CyclicGroup(12).Element(1));   // different group object
    }

    [Fact]
    public void GroupElement_NonAbelianDihedral()
    {
        var d4 = new DihedralGroup(4);
        var r = d4.Element(new DihedralElement(DihedralElementType.Rotation, 1));
        var s = d4.Element(new DihedralElement(DihedralElementType.Reflection, 0));
        Assert.Equal(~r, s * r * s);                       // s r s = r^-1
        Assert.NotEqual(r * s, s * r);
        Assert.Equal(4, r.OrderOfElement);
        Assert.Equal(2, s.OrderOfElement);
    }

    [Fact]
    public void RingElement_FieldArithmetic()
    {
        var f7 = new FiniteField(7);
        var (a, b) = (f7.Element(4), f7.Element(2));
        Assert.Equal(6, (a + b).Value);
        Assert.Equal(2, (a - b).Value);
        Assert.Equal(3, (-a).Value);
        Assert.Equal(1, (a * b).Value);                    // 8 mod 7
        Assert.Equal(2, (a / b).Value);
        Assert.Equal(5, (f7.Element(1) / f7.Element(3)).Value);   // 3 * 5 = 15 = 1
        Assert.Equal(1, (f7.Element(3) ^ 6).Value);        // Fermat
        Assert.Equal(5, (f7.Element(3) ^ -1).Value);
        Assert.Equal(1, (f7.Element(3) ^ 0).Value);
        Assert.Throws<DivideByZeroException>(() => a / f7.Element(0));
        Assert.True(f7.Element(0).IsZero);
    }

    [Fact]
    public void RingElement_ZeroDivisorsAndUnits()
    {
        var z6 = new IntegerModuloRing(6);
        Assert.Equal(0, (z6.Element(2) * z6.Element(3)).Value);
        Assert.Equal(5, (z6.Element(1) / z6.Element(5)).Value);    // 5 is a unit: 5*5 = 25 = 1
        Assert.Throws<InvalidOperationException>(() => z6.Element(1) / z6.Element(2));
        Assert.Null(z6.Element(2).Inverse);
        Assert.Equal(5, z6.Element(5).Inverse!.Value.Value);
    }
}
