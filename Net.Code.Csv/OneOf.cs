using System;
using System.Collections.Generic;
using System.Text;
#nullable enable
namespace Net.Code.Csv
{
    // credits: https://github.com/mcintyre321/OneOf
    /// <summary>A value that is either a <typeparamref name="T0"/> or a <typeparamref name="T1"/>.</summary>
    /// <typeparam name="T0">The first type.</typeparam>
    /// <typeparam name="T1">The second type.</typeparam>
    public record OneOf<T0, T1>
    {
        readonly T0? _value0;
        readonly T1? _value1;
        readonly int _index;

        OneOf(int index, T0? value0 = default, T1? value1 = default)
        {
            _index = index;
            _value0 = value0;
            _value1 = value1;
            if (_value0 == null && _value1 == null) throw new ArgumentNullException("one of either T0 or T1 must be non-null");
        }

        /// <summary>Whether the value is a <typeparamref name="T0"/>.</summary>
        public bool IsT0 => _index == 0;
        /// <summary>Whether the value is a <typeparamref name="T1"/>.</summary>
        public bool IsT1 => _index == 1;

        /// <summary>The value as a <typeparamref name="T0"/>.</summary>
        /// <exception cref="InvalidOperationException">The value is a <typeparamref name="T1"/>.</exception>
        public T0 AsT0 => _index == 0 ? _value0! : throw new InvalidOperationException($"Cannot return as T0 as result is T{_index}");
        /// <summary>The value as a <typeparamref name="T1"/>.</summary>
        /// <exception cref="InvalidOperationException">The value is a <typeparamref name="T0"/>.</exception>
        public T1 AsT1 => _index == 1 ? _value1! : throw new InvalidOperationException($"Cannot return as T1 as result is T{_index}");

        /// <summary>Wraps a <typeparamref name="T0"/>.</summary>
        /// <param name="t">The value.</param>
        public static implicit operator OneOf<T0, T1>(T0 t) => new OneOf<T0, T1>(0, value0: t);
        /// <summary>Wraps a <typeparamref name="T1"/>.</summary>
        /// <param name="t">The value.</param>
        public static implicit operator OneOf<T0, T1>(T1 t) => new OneOf<T0, T1>(1, value1: t);

        /// <summary>Runs the action for the type of the value.</summary>
        /// <param name="f0">Runs when the value is a <typeparamref name="T0"/>.</param>
        /// <param name="f1">Runs when the value is a <typeparamref name="T1"/>.</param>
        public void Switch(Action<T0> f0, Action<T1> f1)
        {
            switch (_index)
            {
                case 0: f0(_value0!); break;
                case 1: f1(_value1!); break;
                default: throw new InvalidOperationException();
            }
        }

        /// <summary>Converts the value with the function for its type.</summary>
        /// <typeparam name="TResult">The type of the result.</typeparam>
        /// <param name="f0">Converts a <typeparamref name="T0"/>.</param>
        /// <param name="f1">Converts a <typeparamref name="T1"/>.</param>
        /// <returns>The result of the function that ran.</returns>
        public TResult Match<TResult>(Func<T0, TResult> f0, Func<T1, TResult> f1)
        {
            return _index switch
            {
                0 => f0(_value0!),
                1 => f1(_value1!),
                _ => throw new InvalidOperationException()
            };
        }

        /// <summary>Wraps a <typeparamref name="T0"/>.</summary>
        /// <param name="input">The value.</param>
        /// <returns>The wrapped value.</returns>
        public static OneOf<T0, T1> FromT0(T0 input) => input;
        /// <summary>Wraps a <typeparamref name="T1"/>.</summary>
        /// <param name="input">The value.</param>
        /// <returns>The wrapped value.</returns>
        public static OneOf<T0, T1> FromT1(T1 input) => input;


        /// <summary>Converts a <typeparamref name="T0"/> value; keeps a <typeparamref name="T1"/> value.</summary>
        /// <typeparam name="TResult">The type of the converted value.</typeparam>
        /// <param name="mapFunc">Converts a <typeparamref name="T0"/>.</param>
        /// <returns>The converted or kept value.</returns>
        public OneOf<TResult, T1> MapT0<TResult>(Func<T0, TResult> mapFunc)
        {
            return _index switch
            {
                0 => mapFunc(AsT0),
                1 => AsT1,
                _ => throw new InvalidOperationException()
            };
        }

        /// <summary>Converts a <typeparamref name="T1"/> value; keeps a <typeparamref name="T0"/> value.</summary>
        /// <typeparam name="TResult">The type of the converted value.</typeparam>
        /// <param name="mapFunc">Converts a <typeparamref name="T1"/>.</param>
        /// <returns>The converted or kept value.</returns>
        public OneOf<T0, TResult> MapT1<TResult>(Func<T1, TResult> mapFunc)
        {
            return _index switch
            {
                0 => AsT0,
                1 => mapFunc(AsT1),
                _ => throw new InvalidOperationException()
            };
        }

        /// <summary>Gets the value when it is a <typeparamref name="T0"/>.</summary>
        /// <param name="value">The value, when it is a <typeparamref name="T0"/>.</param>
        /// <param name="remainder">The value, when it is a <typeparamref name="T1"/>.</param>
        /// <returns>Whether the value is a <typeparamref name="T0"/>.</returns>
        public bool TryPickT0(out T0? value, out T1? remainder)
        {
            value = IsT0 ? AsT0 : default;
            remainder = _index switch
            {
                0 => default,
                1 => AsT1,
                _ => throw new InvalidOperationException()
            };
            return this.IsT0;
        }

        /// <summary>Gets the value when it is a <typeparamref name="T1"/>.</summary>
        /// <param name="value">The value, when it is a <typeparamref name="T1"/>.</param>
        /// <param name="remainder">The value, when it is a <typeparamref name="T0"/>.</param>
        /// <returns>Whether the value is a <typeparamref name="T1"/>.</returns>
        public bool TryPickT1(out T1? value, out T0? remainder)
        {
            value = IsT1 ? AsT1 : default;
            remainder = _index switch
            {
                0 => AsT0,
                1 => default,
                _ => throw new InvalidOperationException()
            };
            return this.IsT1;
        }

        /// <summary>The text of the value.</summary>
        /// <returns>The value's <see cref="object.ToString"/>.</returns>
        public override string? ToString() =>
            _index switch
            {
                0 => _value0!.ToString(),
                1 => _value1!.ToString(),
                _ => throw new InvalidOperationException()
            };
    }
}
