// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

#region Using Statements
using System;
using System.Runtime.CompilerServices;
using DaggerfallConnect.InternalTypes;
#endregion

namespace DaggerfallConnect.Utility
{
    /// <summary>
    /// This class is based on Dave Humphrey's DF_3DSTex.CPP.
    ///  Modified for Daggerfall Connect Library by Gavin Clayton "Interkarma" (www.dfworkshop.net).
    ///  For original version download DFTo3DS at www.uesp.net.
    /// </summary>
    internal class FaceUVTool
    {
        #region Class Structures

        /// <summary>
        /// Describes a single Daggerfall-native vertex.
        /// </summary>
        internal struct DFPurePoint
        {
            public Int32 x;
            public Int32 y;
            public Int32 z;
            public Int32 nx;
            public Int32 ny;
            public Int32 nz;
            public Int32 u;
            public Int32 v;
        }

        /// <summary>
        /// Used to store a 2D point.
        /// </summary>
        private struct DF2DPoint
        {
            public Int32 x;
            public Int32 y;
        }

        /// <summary>
        /// Local type for matrix conversion parameters.
        /// </summary>
        private struct df3duvparams_lt
        {
            public float[] X;
            public float[] Y;
            public float[] Z;
            public float[] U;
            public float[] V;
        }

        /// <summary>
        /// Used to convert XYZ point coordinates to DF UV coordinates.
        /// </summary>
        private struct df3duvmatrix_t
        {
            public float UA;
            public float UB;
            public float UC;
            public float UD;
            public float VA;
            public float VB;
            public float VC;
            public float VD;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Calculates absolute UV values for all points of a face.
        /// </summary>
        /// <param name="faceVertsIn">Source array of native point values.</param>
        /// <param name="faceVertsOut">Destination array for calculated UV values.</param>
        /// <returns>True if successful, otherwise false.</returns>
        public bool ComputeFaceUVCoordinates(ref DFPurePoint[] faceVertsIn, ref DFPurePoint[] faceVertsOut)
        {
            // Get first three vertices of ngon (these three vertices are always non-collinear)
            Vector3 P0 = new Vector3(faceVertsIn[0].x, faceVertsIn[0].y, faceVertsIn[0].z);
            Vector3 P1 = new Vector3(faceVertsIn[1].x, faceVertsIn[1].y, faceVertsIn[1].z);
            Vector3 P2 = new Vector3(faceVertsIn[2].x, faceVertsIn[2].y, faceVertsIn[2].z);

            // Create coplanar vectors from p1->p0 and p2->p0. Keep every
            // floating-point operation in the projection basis explicit so a
            // compiler cannot fuse a multiply with a neighbouring addition.
            Vector3 V0 = SubtractVector3Deterministic(P1, P0);
            Vector3 V1 = SubtractVector3Deterministic(P2, P0);

            // Orthogonalize V1
            double v1DotV0 = DotProductDeterministic(V1, V0);
            double v0DotV0 = DotProductDeterministic(V0, V0);
            double orthogonalizationScale = DivideDouble(v1DotV0, v0DotV0);
            Vector3 orthogonalComponent = MultiplyVector3Deterministic(V0, orthogonalizationScale);
            V1 = SubtractVector3Deterministic(V1, orthogonalComponent);

            // Normalize both vectors
            V0 = NormalizeVector3Deterministic(V0);
            V1 = NormalizeVector3Deterministic(V1);

            // Compute first three vertices in 2D space
            DF2DPoint p0, p1, p2;
            p0.x = (Int32)DotProductDeterministic(P0, V0);
            p0.y = (Int32)DotProductDeterministic(P0, V1);
            p1.x = (Int32)DotProductDeterministic(P1, V0);
            p1.y = (Int32)DotProductDeterministic(P1, V1);
            p2.x = (Int32)DotProductDeterministic(P2, V0);
            p2.y = (Int32)DotProductDeterministic(P2, V1);

            // Initialise the params struct
            df3duvparams_lt Params = new df3duvparams_lt();
            Params.X = new float[4];
            Params.Y = new float[4];
            Params.Z = new float[4];
            Params.U = new float[4];
            Params.V = new float[4];

            // Initialise the conversion matrix
            df3duvmatrix_t Matrix = new df3duvmatrix_t();
            Matrix.UA = 1.0f;
            Matrix.UB = 0.0f;
            Matrix.UC = 0.0f;
            Matrix.UD = 0.0f;
            Matrix.VA = 0.0f;
            Matrix.VB = 1.0f;
            Matrix.VC = 0.0f;
            Matrix.UD = 0.0f;

            // Store the first 3 points of texture coordinates
            Params.U[0] = faceVertsIn[0].u;
            Params.U[1] = faceVertsIn[1].u + Params.U[0];
            Params.U[2] = faceVertsIn[2].u + Params.U[1];
            Params.V[0] = faceVertsIn[0].v;
            Params.V[1] = faceVertsIn[1].v + Params.V[0];
            Params.V[2] = faceVertsIn[2].v + Params.V[1];

            // Get and store the 1st point coordinates in face
            Params.X[0] = p0.x;
            Params.Y[0] = p0.y;
            Params.Z[0] = 0;

            // Get and store the 2nd point coordinates in face
            Params.X[1] = p1.x;
            Params.Y[1] = p1.y;
            Params.Z[1] = 0;

            // Get and store the 3rd point coordinates in face
            Params.X[2] = p2.x;
            Params.Y[2] = p2.y;
            Params.Z[2] = 0;

            // Compute the solution using an XY linear equation
            if (!l_ComputeDFUVMatrixXY(ref Matrix, ref Params))
                return false;

            // Assign matrix to all points if successful
            Int32 u = 0, v = 0;
            for (int point = 0; point < faceVertsIn.Length; point++)
            {
                if (point > 2)
                {
                    // Use generated matrix to calculate UV value from 2D point
                    DF2DPoint pn;
                    Vector3 PN = new Vector3(faceVertsIn[point].x, faceVertsIn[point].y, faceVertsIn[point].z);
                    pn.x = (Int32)DotProductDeterministic(PN, V0);
                    pn.y = (Int32)DotProductDeterministic(PN, V1);
                    u = (Int32)EvaluateMatrixCoordinate(pn.x, pn.y, Matrix.UA, Matrix.UB, Matrix.UD);
                    v = (Int32)EvaluateMatrixCoordinate(pn.x, pn.y, Matrix.VA, Matrix.VB, Matrix.VD);
                }
                else if (point == 0)
                {
                    // UV[0] is absolute
                    u = faceVertsIn[0].u;
                    v = faceVertsIn[0].v;
                }
                else if (point == 1)
                {
                    // UV[1] is a delta from UV[0]
                    u = faceVertsIn[0].u + faceVertsIn[1].u;
                    v = faceVertsIn[0].v + faceVertsIn[1].v;
                }
                else if (point == 2)
                {
                    // UV[2] is a delta from UV[1] + UV[0]
                    u = faceVertsIn[0].u + faceVertsIn[1].u + faceVertsIn[2].u;
                    v = faceVertsIn[0].v + faceVertsIn[1].v + faceVertsIn[2].v;
                }

                // Write outgoing point
                faceVertsOut[point].x = faceVertsIn[point].x;
                faceVertsOut[point].y = faceVertsIn[point].y;
                faceVertsOut[point].z = faceVertsIn[point].z;
                faceVertsOut[point].nx = faceVertsIn[point].nx;
                faceVertsOut[point].ny = faceVertsIn[point].ny;
                faceVertsOut[point].nz = faceVertsIn[point].nz;
                faceVertsOut[point].u = u;
                faceVertsOut[point].v = v;
            }

            return true;
        }

        #endregion

        #region Private Methods

        /*===========================================================================
        *
        * Local Function - boolean l_ComputeDFUVMatrixXY (Matrix, Params);
        *
        * Computes the UV conversion parameters from the given input based on
        * the formula:
        *			U = AX + BY + D
        *
        * Returns FALSE on any error.  For use on faces with 0 Z-coordinates.
        *
        *=========================================================================*/
        private bool l_ComputeDFUVMatrixXY(ref df3duvmatrix_t matrix, ref df3duvparams_lt param)
        {
            float determinant;
            float[] Xi = new float[3];
            float[] Yi = new float[3];
            float[] Zi = new float[3];

            /* Compute the determinant of the coefficient matrix */
            determinant = (float)SubtractDouble(
                SubtractDouble(
                    SubtractDouble(
                        AddDouble(
                            AddDouble(
                                MultiplyDouble(param.X[0], param.Y[1]),
                                MultiplyDouble(param.Y[0], param.X[2])),
                            MultiplyDouble(param.X[1], param.Y[2])),
                        MultiplyDouble(param.Y[1], param.X[2])),
                    MultiplyDouble(param.Y[0], param.X[1])),
                MultiplyDouble(param.X[0], param.Y[2]));

            /* Check for a singular matrix indicating no valid solution */
            if (determinant == 0)
            {
                return false;
            }

            /* Compute parameters of the the inverted XYZ matrix */
            Xi[0] = (float)DivideDouble(SubtractDouble(param.Y[1], param.Y[2]), determinant);
            Xi[1] = (float)DivideDouble(SubtractDouble(param.X[2], param.X[1]), determinant);
            Xi[2] = (float)DivideDouble(
                SubtractDouble(
                    MultiplyDouble(param.X[1], param.Y[2]),
                    MultiplyDouble(param.X[2], param.Y[1])),
                determinant);

            Yi[0] = (float)DivideDouble(SubtractDouble(param.Y[2], param.Y[0]), determinant);
            Yi[1] = (float)DivideDouble(SubtractDouble(param.X[0], param.X[2]), determinant);
            Yi[2] = (float)DivideDouble(
                AddDouble(
                    -MultiplyDouble(param.X[0], param.Y[2]),
                    MultiplyDouble(param.X[2], param.Y[0])),
                determinant);

            Zi[0] = (float)DivideDouble(SubtractDouble(param.Y[0], param.Y[1]), determinant);
            Zi[1] = (float)DivideDouble(SubtractDouble(param.X[1], param.X[0]), determinant);
            Zi[2] = (float)DivideDouble(
                SubtractDouble(
                    MultiplyDouble(param.X[0], param.Y[1]),
                    MultiplyDouble(param.X[1], param.Y[0])),
                determinant);

            /* Compute the UV conversion parameters */
            matrix.UA = (float)AddDouble(
                AddDouble(
                    MultiplyDouble(param.U[0], Xi[0]),
                    MultiplyDouble(param.U[1], Yi[0])),
                MultiplyDouble(param.U[2], Zi[0]));
            matrix.UB = (float)AddDouble(
                AddDouble(
                    MultiplyDouble(param.U[0], Xi[1]),
                    MultiplyDouble(param.U[1], Yi[1])),
                MultiplyDouble(param.U[2], Zi[1]));
            matrix.UC = (float)0.0;
            matrix.UD = (float)AddDouble(
                AddDouble(
                    MultiplyDouble(param.U[0], Xi[2]),
                    MultiplyDouble(param.U[1], Yi[2])),
                MultiplyDouble(param.U[2], Zi[2]));

            matrix.VA = (float)AddDouble(
                AddDouble(
                    MultiplyDouble(param.V[0], Xi[0]),
                    MultiplyDouble(param.V[1], Yi[0])),
                MultiplyDouble(param.V[2], Zi[0]));
            matrix.VB = (float)AddDouble(
                AddDouble(
                    MultiplyDouble(param.V[0], Xi[1]),
                    MultiplyDouble(param.V[1], Yi[1])),
                MultiplyDouble(param.V[2], Zi[1]));
            matrix.VC = (float)0.0;
            matrix.VD = (float)AddDouble(
                AddDouble(
                    MultiplyDouble(param.V[0], Xi[2]),
                    MultiplyDouble(param.V[1], Yi[2])),
                MultiplyDouble(param.V[2], Zi[2]));

            return true;
        }

        // Each scalar operation is an explicit binary64 rounding boundary. This is
        // used for basis projection, matrix solving, and the final affine UV value.
        // Matrix coefficients retain their existing binary32 assignment rounding;
        // casts to Int32 retain truncation toward zero.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double AddDouble(double left, double right)
        {
            return left + right;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double SubtractDouble(double left, double right)
        {
            return left - right;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double MultiplyDouble(double left, double right)
        {
            return left * right;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double DivideDouble(double left, double right)
        {
            return left / right;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double SquareRootDouble(double value)
        {
            return Math.Sqrt(value);
        }

        private static Vector3 SubtractVector3Deterministic(Vector3 left, Vector3 right)
        {
            return new Vector3(
                SubtractDouble(left.X, right.X),
                SubtractDouble(left.Y, right.Y),
                SubtractDouble(left.Z, right.Z));
        }

        private static Vector3 MultiplyVector3Deterministic(Vector3 vector, double scalar)
        {
            return new Vector3(
                MultiplyDouble(vector.X, scalar),
                MultiplyDouble(vector.Y, scalar),
                MultiplyDouble(vector.Z, scalar));
        }

        private static double DotProductDeterministic(Vector3 left, Vector3 right)
        {
            double xProduct = MultiplyDouble(left.X, right.X);
            double yProduct = MultiplyDouble(left.Y, right.Y);
            double xySum = AddDouble(xProduct, yProduct);
            double zProduct = MultiplyDouble(left.Z, right.Z);
            return AddDouble(xySum, zProduct);
        }

        private static Vector3 NormalizeVector3Deterministic(Vector3 vector)
        {
            double magnitudeSquared = DotProductDeterministic(vector, vector);
            double magnitude = SquareRootDouble(magnitudeSquared);
            if (magnitude == 0)
                throw new DivideByZeroException("Cannot normalize a zero-length vector.");

            double inverseMagnitude = DivideDouble(1.0, magnitude);
            return MultiplyVector3Deterministic(vector, inverseMagnitude);
        }

        private static double EvaluateMatrixCoordinate(int x, int y, float axisX, float axisY, float offset)
        {
            double result = MultiplyDouble(x, axisX);
            result = AddDouble(result, MultiplyDouble(y, axisY));
            return AddDouble(result, offset);
        }
        /*===========================================================================
         *		End of Function l_ComputeDFUVMatrixXY()
         *=========================================================================*/

        #endregion
    }
}
