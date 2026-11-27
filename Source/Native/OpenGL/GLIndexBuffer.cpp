
#include "Precomp.h"
#include "GLIndexBuffer.h"
#include "GLRenderDevice.h"

GLIndexBuffer::~GLIndexBuffer()
{
	Finalize();
}

void GLIndexBuffer::Finalize()
{
	if (Device)
	{
		Device->mIndexBuffers.erase(ItBuffer);
		Device = nullptr;

		if (mBuffer != 0)
			glDeleteBuffers(1, &mBuffer);
		mBuffer = 0;
	}
}

GLuint GLIndexBuffer::GetBuffer()
{
	if (mBuffer == 0)
		glGenBuffers(1, &mBuffer);
	return mBuffer;
}
