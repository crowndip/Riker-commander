namespace RikerCommander.Services.Abstractions.Specifications;

public interface ISpecification<in T>
{
    bool IsSatisfiedBy(T nodeModel);
}